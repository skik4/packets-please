using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace PacketsPlease.Core
{
    enum SearchEnd { Found, Partly, Nothing, NotNeeded, NoInternet }

    sealed class SearchResult
    {
        public SearchEnd End;
        public Strategy Strategy;
        public SiteReport Report;
    }

    /// <summary>Search progress for the window: which paper is on the desk and what was decided about it.</summary>
    interface ISearchWatcher
    {
        void Trying(Strategy strategy, int number, int total);
        void Tried(Strategy strategy, SiteReport report, bool fits);
    }

    /// <summary>
    /// The strategy search. First looks at what opens without a bypass, then tries strategies in order
    /// and stops at the first one with which everything opens and downloads.
    /// </summary>
    sealed class StrategySearch
    {
        readonly IEngine engine;
        readonly IProbe probe;
        readonly ISearchWatcher watcher;

        public StrategySearch(IEngine engine, IProbe probe, ISearchWatcher watcher)
        {
            this.engine = engine;
            this.probe = probe;
            this.watcher = watcher;
        }

        /// <summary>The order: what already worked in this network, then the rest, the not recommended ones last.</summary>
        public static List<Strategy> Order(IReadOnlyList<Strategy> all, IEnumerable<string> known, string after = null)
        {
            var first = known.Select(n => all.FirstOrDefault(s => string.Equals(s.Name, n, StringComparison.OrdinalIgnoreCase))).Where(s => s != null).Distinct().ToList();
            var order = first.Concat(all.Where(s => !s.NotRecommended).Except(first)).Concat(all.Where(s => s.NotRecommended).Except(first)).ToList();
            if (after == null) return order;

            // "Try another": start from the next one and leave the current one for the very end
            var at = order.FindIndex(s => string.Equals(s.Name, after, StringComparison.OrdinalIgnoreCase));
            return at < 0 ? order : order.Skip(at + 1).Concat(order.Take(at + 1)).ToList();
        }

        public async Task<SearchResult> RunAsync(CoreFolder core, IReadOnlyList<Strategy> order, CancellationToken cancel)
        {
            await engine.StopAsync().ConfigureAwait(false);
            var bare = await probe.CheckAsync(Look.Full, cancel).ConfigureAwait(false);
            Log.Write("Без обхода: " + bare);
            if (bare.All) return new SearchResult { End = SearchEnd.NotNeeded, Report = bare };
            if (bare.None && !await probe.InternetAsync(cancel).ConfigureAwait(false)) return new SearchResult { End = SearchEnd.NoInternet, Report = bare };

            Strategy best = null;
            var bestReport = bare;
            for (var i = 0; i < order.Count; i++)
            {
                cancel.ThrowIfCancellationRequested();
                var strategy = order[i];
                watcher.Trying(strategy, i + 1, order.Count);
                var report = await TryAsync(core, strategy, cancel).ConfigureAwait(false);
                Log.Write("Подбор, " + strategy.Name + ": " + report);
                watcher.Tried(strategy, report, report.All);
                if (report.All) return new SearchResult { End = SearchEnd.Found, Strategy = strategy, Report = report };
                if (report.Score > bestReport.Score) { best = strategy; bestReport = report; }
            }

            if (best == null)
            {
                await engine.StopAsync().ConfigureAwait(false);
                return new SearchResult { End = SearchEnd.Nothing, Report = bare };
            }
            await engine.StartAsync(core, best, cancel).ConfigureAwait(false);
            return new SearchResult { End = SearchEnd.Partly, Strategy = best, Report = bestReport };
        }

        async Task<SiteReport> TryAsync(CoreFolder core, Strategy strategy, CancellationToken cancel)
        {
            try { await engine.StartAsync(core, strategy, cancel).ConfigureAwait(false); }
            catch (CoreException e)
            {
                Log.Write(strategy.Name + ": " + e.Message);
                return new SiteReport();
            }
            var quick = await probe.CheckAsync(Look.Quick, cancel).ConfigureAwait(false);
            // the quick check drops the clearly bad ones, the download decides
            return quick.None ? quick : await probe.CheckAsync(Look.Full, cancel).ConfigureAwait(false);
        }
    }
}
