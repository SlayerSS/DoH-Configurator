using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace DoHConfigurator
{
    internal enum Phase
    {
        Ready, Waiting, Running, Stopped, Done
    }
    internal enum ViewKind
    {
        All, Success, Partial, Failed, Starred
    }

    internal sealed class Entry
    {
        public readonly string Url;
        public readonly string Host;
        public Phase State;
        public BypassCheckResult Result;
        public bool Good
        {
            get
            {
                return Result != null && Result.BypassWorks;
            }
        }
        public Entry(string url)
        {
            Url = url;
            Host = new Uri(url).Authority;
        }
        public string Status
        {
            get
            {
                if (State == Phase.Waiting)
                    return "В очереди";
                if (State == Phase.Running)
                    return "Проверка…";
                if (State == Phase.Stopped)
                    return "Остановлено";
                if (Result == null)
                    return "Не проверен";
                if (Good)
                    return "HTTPS 2xx";
                return Result.DnsOk ? "Только DNS" : "Ошибка DoH";
            }
        }
        public bool Matches(ViewKind kind, ISet<string> stars)
        {
            switch (kind)
            {
                case ViewKind.Starred:
                    return stars.Contains(Url);
                case ViewKind.Success:
                    return Good;
                case ViewKind.Partial:
                    return !Good && Result != null && Result.DnsOk;
                case ViewKind.Failed:
                    return Result != null && !Result.DnsOk;
                default:
                    return true;
            }
        }
    }

    // Workers enqueue immutable messages. Only the UI thread mutates entries.
    internal sealed class Scan
    {
        private sealed class Update
        {
            internal int Index;
            internal BypassCheckResult Result;
        }
        private readonly ConcurrentQueue<Update> pending = new ConcurrentQueue<Update>();
        private int submitted;
        private readonly HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
        public readonly List<Entry> Entries;
        public int Count
        {
            get; private set;
        }
        public int Successes
        {
            get; private set;
        }
        public Entry Best
        {
            get; private set;
        }
        public Scan(IEnumerable<string> urls)
        {
            Entries = new List<Entry>();
            Append(urls);
        }

        // The UI can append catalog rows while workers read their immutable batch.
        public int Append(IEnumerable<string> urls)
        {
            int before = Entries.Count;
            foreach (string url in urls.Where(Wire.Endpoint).Select(s => new Uri(s).AbsoluteUri))
                if (seen.Add(url))
                    Entries.Add(new Entry(url));
            return Entries.Count - before;
        }

        public Task Start(int concurrency, Func<string, CancellationToken, Task<BypassCheckResult>> probe, CancellationToken token)
        {
            if (concurrency < 1)
                throw new ArgumentOutOfRangeException("concurrency");
            int offset = submitted;
            int next = -1;
            var batch = Entries.Skip(offset).Select(e => e.Url).ToArray();
            submitted = Entries.Count;
            for (int i = offset; i < submitted; i++)
                Entries[i].State = Phase.Waiting;
            var jobs = new List<Task>();
            for (int i = 0; i < Math.Min(batch.Length, concurrency); i++)
                jobs.Add(Task.Run(async delegate
                {
                    while (!token.IsCancellationRequested)
                    {
                        int k = Interlocked.Increment(ref next);
                        if (k >= batch.Length)
                            break;
                        pending.Enqueue(new Update { Index = offset + k });
                        BypassCheckResult answer;
                        try
                        {
                            answer = await probe(batch[k], token).ConfigureAwait(false);
                        }
                        catch (Exception e)
                        {
                            if (token.IsCancellationRequested)
                                break;
                            answer = new BypassCheckResult { Detail = e.Message };
                        }
                        if (token.IsCancellationRequested)
                            break;
                        pending.Enqueue(new Update { Index = offset + k, Result = answer ?? new BypassCheckResult { Detail = "Нет ответа" } });
                    }
                }));
            return Task.WhenAll(jobs);
        }

        public bool Drain(Action<int> invalidate)
        {
            Update u;
            bool dirty = false;
            while (pending.TryDequeue(out u))
            {
                var item = Entries[u.Index];
                item.Result = u.Result;
                item.State = u.Result == null ? Phase.Running : Phase.Done;
                if (u.Result != null)
                {
                    Count++;
                    if (item.Good)
                    {
                        Successes++;
                        if (Best == null || item.Result.ElapsedMs < Best.Result.ElapsedMs)
                            Best = item;
                    }
                }
                invalidate(u.Index);
                dirty = true;
            }
            return dirty;
        }

        public void Finish()
        {
            Drain(i => { });
            foreach (var item in Entries)
                if (item.State == Phase.Waiting || item.State == Phase.Running)
                    item.State = Phase.Stopped;
        }

        public List<Entry> Sorted()
        {
            return Entries.OrderBy(x => x.Good ? 0 : x.Result == null ? 3 : x.Result.DnsOk ? 1 : 2)
                .ThenBy(x => x.Result == null ? int.MaxValue : x.Result.ElapsedMs).ToList();
        }
    }
}
