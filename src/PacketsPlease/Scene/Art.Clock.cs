using System;
using static System.Math;
using static PacketsPlease.Scene.Draw;

namespace PacketsPlease.Scene
{
    /// <summary>A flip clock and a desk calendar at the back of the counter. They are only a part of the room: the phone and the mug cover them.</summary>
    static partial class Art
    {
        /// <summary>The time and the day are real, the year never changes: visitors do not get older.</summary>
        public const int Year = 1982;

        static readonly string[] Months = { "ЯНВ", "ФЕВ", "МАР", "АПР", "МАЯ", "ИЮН", "ИЮЛ", "АВГ", "СЕН", "ОКТ", "НОЯ", "ДЕК" };

        /// <summary>What stands in front of the clock and the calendar.</summary>
        public static Layer OnCounter() => Memo("counter", () =>
        {
            var p = new Layer(120, 170);
            PhoneAndMug(p);
            return p;
        });

        /// <summary>Drawn with the colours of the booth.</summary>
        public static Layer Clock(DateTime now)
        {
            var p = new Layer(120, 110);
            FlipClock(p, now);
            Calendar(p, now);
            return p;
        }

        static void FlipClock(Layer p, DateTime now)
        {
            const double left = 24.5, top = 77, wide = 20, low = 86.5;
            p.Area(left + 2, 84, wide + 3, 3.5, (x, y) => x < left + wide + 2.5 - (y - 84) * 0.4 ? 'a' : '\0');
            p.Area(left, top, wide, low - top, (x, y) =>
            {
                if ((x < left + 0.5 || x >= left + wide - 0.5) && y < top + 0.5) return '\0';
                return x >= left + wide - 1.5 ? 'k' : y < top + 0.5 || x < left + 0.5 ? 'l' : 'j';
            });
            p.Rect(left + 1.5, top + 1.5, 16, 6, 'u');
            foreach (var (text, x) in new[] { (now.ToString("HH"), left + 2), (now.ToString("mm"), left + 10) })
            {
                p.Rect(x, top + 2, 7, 5, 'v');
                p.Rect(x, top + 4.5, 7, 0.5, 'u');
                p.Word(text, x + 0.5, top + 2.5, 'n', 0.5, 7);
            }
        }

        static void Calendar(Layer p, DateTime now)
        {
            const double left = 88.5, top = 77, wide = 14, low = 95;
            var rest = now.DayOfWeek == DayOfWeek.Saturday || now.DayOfWeek == DayOfWeek.Sunday;
            void Centre(string text, double y, char c, double k) => p.Word(text, left + (wide - 0.5 - (text.Length * 6 - 1) * k) / 2, y, c, k);
            p.Area(left + 2, 89, wide + 3, 7.5, (x, y) => x < left + wide + 2.5 - (y - 89) * 0.3 ? 'a' : '\0');
            // the edges of the days that are still ahead, the sheet, the strip with the year
            p.Rect(left + wide, top + 1, 0.5, low - top - 1, 'q');
            p.Rect(left, top, wide, low - top, 'm');
            p.Rect(left, top, wide - 0.5, low - top - 0.5, 'n');
            p.Rect(left, top, wide - 1, low - top - 1, 'o');
            p.Rect(left, top, wide, 4.5, 'r');
            p.Rect(left, top, wide, 0.5, 's');
            Centre(Str(Year), top + 1, 'n', 0.5);
            Centre(Str(now.Day), top + 6, rest ? 's' : 'w', 1);
            Centre(Months[now.Month - 1], top + 13.5, rest ? 's' : 'w', 0.5);
            foreach (var x in new[] { 2.5, 10 }) p.Rect(left + x, top - 1, 0.5, 2, 'x');
        }
    }
}
