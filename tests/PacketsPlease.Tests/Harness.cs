using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

namespace PacketsPlease.Tests
{
    [AttributeUsage(AttributeTargets.Method)]
    sealed class TestAttribute : Attribute
    {
        public string Name { get; }
        public TestAttribute(string name) => Name = name;
    }

    /// <summary>Набор, который меняет систему и требует прав администратора. Запускается только словом real.</summary>
    [AttributeUsage(AttributeTargets.Class)]
    sealed class RealAttribute : Attribute { }

    /// <summary>Набор, который запускается, только если назвать его в only=: на него нужно отдельное согласие или он нужен для разбора.</summary>
    [AttributeUsage(AttributeTargets.Class)]
    sealed class AskedAttribute : Attribute { }

    /// <summary>Набор, который нельзя выполнять одновременно с другими.</summary>
    [AttributeUsage(AttributeTargets.Class)]
    sealed class AloneAttribute : Attribute { }

    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            // копия этой программы под именем winws2.exe изображает настоящий winws2
            if (Path.GetFileNameWithoutExtension(Process.GetCurrentProcess().MainModule.FileName).Equals("winws2", StringComparison.OrdinalIgnoreCase)) return FakeWinws.Run(args);
            if (args.Length == 2 && args[0] == "hold") return Hold(args[1]);
            return Suite.Run(args);
        }

        // запускает поддельный winws2 и ждёт, пока его самого не убьют
        static int Hold(string core)
        {
            var folder = new Core.CoreFolder(core);
            new Core.Engine().StartAsync(folder, folder.Strategies[0], System.Threading.CancellationToken.None).Wait();
            Console.WriteLine("held");
            System.Threading.Thread.Sleep(30000);
            return 0;
        }
    }

    static class Suite
    {
        static readonly StringBuilder Report = new StringBuilder();

        public static int Run(string[] args)
        {
            try { Console.OutputEncoding = Encoding.UTF8; } catch (IOException) { }
            var real = args.Contains("real");
            var filter = args.FirstOrDefault(a => a.StartsWith("only=", StringComparison.Ordinal))?.Substring(5).Split(',');
            var output = args.FirstOrDefault(a => a.StartsWith("report=", StringComparison.Ordinal))?.Substring(7);
            WindowTests.Shots = args.FirstOrDefault(a => a.StartsWith("shots=", StringComparison.Ordinal))?.Substring(6);
            Temp.CleanOld();
            var clock = Stopwatch.StartNew();
            var failed = 0;
            var total = 0;

            var classes = Assembly.GetExecutingAssembly().GetTypes().Where(t => t.IsDefined(typeof(RealAttribute)) == real && (!t.IsDefined(typeof(AskedAttribute)) || filter != null && filter.Any(f => f.StartsWith(t.Name, StringComparison.OrdinalIgnoreCase)))).Select(t => new { Type = t, Tests = t.GetMethods(BindingFlags.Static | BindingFlags.Public).Where(m => m.IsDefined(typeof(TestAttribute)) && (filter == null || filter.Any(f => (t.Name + "." + m.Name).IndexOf(f, StringComparison.OrdinalIgnoreCase) >= 0))).OrderBy(m => m.MetadataToken).ToList() }).Where(c => c.Tests.Count > 0).ToList();
            Action<Type, List<MethodInfo>> run = (type, tests) =>
            {
                foreach (var test in tests)
                {
                    var watch = Stopwatch.StartNew();
                    string error = null;
                    try { (test.Invoke(null, null) as Task)?.GetAwaiter().GetResult(); }
                    catch (Exception e)
                    {
                        while (e is TargetInvocationException && e.InnerException != null) e = e.InnerException;
                        error = e is CheckException ? e.Message : e.ToString();
                    }
                    lock (Report)
                    {
                        total++;
                        if (error != null) failed++;
                        Line((error == null ? "  ok    " : "  ОШИБКА ") + type.Name + ": " + test.GetCustomAttribute<TestAttribute>().Name + "  (" + watch.ElapsedMilliseconds + " мс)" + (error == null ? "" : "\r\n         " + error.Replace("\n", "\n         ")));
                    }
                }
            };

            var alone = classes.Where(c => real || c.Type.IsDefined(typeof(AloneAttribute))).ToList();
            Task.WaitAll(classes.Except(alone).Select(c => Task.Factory.StartNew(() => run(c.Type, c.Tests), TaskCreationOptions.LongRunning)).ToArray());
            foreach (var c in alone) run(c.Type, c.Tests);

            Line("");
            Line("Проверок: " + total + ", с ошибкой: " + failed + ", время: " + clock.Elapsed.TotalSeconds.ToString("0.0") + " с");
            if (output != null) File.WriteAllText(output, Report.ToString(), new UTF8Encoding(true));
            Temp.Clean();
            return failed == 0 && total > 0 ? 0 : 1;
        }

        public static void Line(string text)
        {
            lock (Report) { Report.AppendLine(text); Console.WriteLine(text); }
        }
    }

    class CheckException : Exception { public CheckException(string message) : base(message) { } }

    static class Check
    {
        public static void That(bool condition, string message) { if (!condition) throw new CheckException(message); }
        public static void Same<T>(T expected, T actual, string what = "") { if (!Equals(expected, actual)) throw new CheckException(what + " ждали «" + expected + "», получили «" + actual + "»"); }
        public static void List(IEnumerable<string> actual, params string[] expected) => Same(string.Join(", ", expected), string.Join(", ", actual));
        public static async Task<T> Throws<T>(Func<Task> action) where T : Exception
        {
            try { await action().ConfigureAwait(false); }
            catch (T e) { return e; }
            throw new CheckException("ждали ошибку " + typeof(T).Name);
        }
        public static async Task Until(Func<bool> condition, string what, int limit = 5000)
        {
            var watch = Stopwatch.StartNew();
            while (!condition())
            {
                if (watch.ElapsedMilliseconds > limit) throw new CheckException("не дождались: " + what);
                await Task.Delay(10).ConfigureAwait(false);
            }
        }
    }

    static class Temp
    {
        static readonly string Root = Path.Combine(Path.GetTempPath(), "packetsplease-tests-" + Process.GetCurrentProcess().Id);
        static int next;
        public static string Folder(string name = "t")
        {
            var folder = Path.Combine(Root, name + System.Threading.Interlocked.Increment(ref next));
            Directory.CreateDirectory(folder);
            return folder;
        }
        // WinDivert.dll занята до конца прогона, поэтому папку прошлого прогона убирает следующий
        public static void CleanOld()
        {
            foreach (var folder in Directory.GetDirectories(Path.GetTempPath(), "packetsplease-tests-*"))
            {
                if (!int.TryParse(folder.Substring(folder.LastIndexOf('-') + 1), out var id) || Process.GetProcesses().Any(p => p.Id == id)) continue;
                try { Directory.Delete(folder, true); }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
            }
        }
        public static void Clean()
        {
            for (var i = 0; i < 5 && Directory.Exists(Root); i++)
                try { Directory.Delete(Root, true); }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { System.Threading.Thread.Sleep(200); }
        }
    }
}
