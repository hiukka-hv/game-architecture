using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.IAP;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Save;

namespace Game.Persistent.IAP
{
    /// <summary>
    /// Purchase reports waiting for the backend, kept in the save so a closed app or a lost connection loses none.
    /// Reports go out in order, those that failed before after the others, so one the backend never accepts does not
    /// hold back the rest; a flush stops after <see cref="MaxFailuresInARow"/> failures in a row. The next flush comes
    /// with the next purchase or from <see cref="IAPPurchaseReportRetry"/>. Holds at most <see cref="Capacity"/>
    /// reports, dropping the oldest. Calls are serialized by one gate; sending runs outside it, one flush at a time.
    /// </summary>
    public sealed class IAPPurchaseReportQueue
    {
        public const int Capacity = 50;
        internal const int MaxFailuresInARow = 3;
        private const int SchemaVersion = 1;

        private readonly IVersionedSaveService _save;
        private readonly string _saveKey;
        private readonly IIAPPurchaseReporter _reporter;
        private readonly ILogService _logging;
        private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);
        private readonly HashSet<string> _failed = new HashSet<string>(StringComparer.Ordinal);

        private List<IAPPurchaseReport> _reports;
        private int _flushing;

        public IAPPurchaseReportQueue(IVersionedSaveService save, string saveKey, IIAPPurchaseReporter reporter,
            ILogService logging)
        {
            _save = save ?? throw new ArgumentNullException(nameof(save));
            SaveKeyValidator.Validate(saveKey);
            _saveKey = saveKey;
            _reporter = reporter ?? throw new ArgumentNullException(nameof(reporter));
            _logging = logging?.For<IAPPurchaseReportQueue>() ?? throw new ArgumentNullException(nameof(logging));
        }

        /// <summary>Reports still waiting; 0 before the queue is first loaded.</summary>
        public int Count => _reports?.Count ?? 0;

        public event Action ReportsLeft;

        /// <summary>Saves the report; an order already queued is not added twice.</summary>
        public async Task EnqueueAsync(IAPPurchaseReport report, CancellationToken cancellationToken = default)
        {
            if (report == null)
            {
                throw new ArgumentNullException(nameof(report));
            }

            await EditAsync(reports =>
            {
                if (reports.Any(queued => queued.OrderId == report.OrderId))
                {
                    return false;
                }

                reports.Add(report);
                int overflow = reports.Count - Capacity;
                if (overflow > 0)
                {
                    _logging.Warning($"IAP report queue is full; dropping the {overflow} oldest report(s).");
                    reports.RemoveRange(0, overflow);
                }

                return true;
            }, cancellationToken);
        }

        /// <summary>Sends waiting reports; returns how many still wait. A running flush is not repeated.</summary>
        public async Task<int> FlushAsync(CancellationToken cancellationToken = default)
        {
            if (Interlocked.Exchange(ref _flushing, 1) == 1)
            {
                return Count;
            }

            var done = new HashSet<string>(StringComparer.Ordinal);
            try
            {
                List<IAPPurchaseReport> waiting = await SnapshotAsync(cancellationToken);
                int failures = 0;
                foreach (IAPPurchaseReport report in waiting.OrderBy(item => _failed.Contains(item.OrderId)).ToList())
                {
                    if (await SendAsync(report, cancellationToken))
                    {
                        failures = 0;
                        _failed.Remove(report.OrderId);
                        done.Add(report.OrderId);
                        continue;
                    }

                    _failed.Add(report.OrderId);
                    if (++failures == MaxFailuresInARow)
                    {
                        break;
                    }
                }
            }
            finally
            {
                try
                {
                    // Sent reports leave the queue even when the flush stops early, so they are not sent twice.
                    if (done.Count > 0)
                    {
                        await EditAsync(reports => reports.RemoveAll(report => done.Contains(report.OrderId)) > 0,
                            CancellationToken.None);
                    }
                }
                finally
                {
                    Interlocked.Exchange(ref _flushing, 0);
                }
            }

            if (Count > 0)
            {
                ReportsLeft?.Invoke();
            }

            return Count;
        }

        // False keeps the report: the backend asked to retry later, or the reporter failed.
        private async Task<bool> SendAsync(IAPPurchaseReport report, CancellationToken cancellationToken)
        {
            IAPPurchaseReportOutcome outcome;
            try
            {
                outcome = await _reporter.ReportAsync(report, cancellationToken);
            }
            catch (Exception exception) when (!(exception is OperationCanceledException))
            {
                _logging.Warning($"Reporting IAP order '{report.OrderId}' failed; it stays queued.", exception);
                return false;
            }

            if (outcome == IAPPurchaseReportOutcome.Discard)
            {
                _logging.Warning($"IAP report for order '{report.OrderId}' was refused and dropped.");
            }

            return outcome != IAPPurchaseReportOutcome.RetryLater;
        }

        /// <summary>Starts a flush without waiting; a failure is logged and the reports stay queued.</summary>
        public async void FlushInBackground()
        {
            try
            {
                await FlushAsync();
            }
            catch (Exception exception)
            {
                _logging.Warning("Sending IAP reports failed; they stay queued.", exception);
            }
        }

        private async Task<List<IAPPurchaseReport>> SnapshotAsync(CancellationToken cancellationToken)
        {
            await _gate.WaitAsync(cancellationToken);
            try
            {
                return (await LoadAsync(cancellationToken)).ToList();
            }
            finally
            {
                _gate.Release();
            }
        }

        private async Task EditAsync(Func<List<IAPPurchaseReport>, bool> edit, CancellationToken cancellationToken)
        {
            await _gate.WaitAsync(cancellationToken);
            try
            {
                // The edit works on a copy: the cache changes only once the save succeeded.
                List<IAPPurchaseReport> reports = (await LoadAsync(cancellationToken)).ToList();
                if (edit(reports))
                {
                    await _save.SaveAsync(_saveKey, new QueueData { Reports = reports }, SchemaVersion,
                        cancellationToken);
                    _reports = reports;
                }
            }
            finally
            {
                _gate.Release();
            }
        }

        private async Task<List<IAPPurchaseReport>> LoadAsync(CancellationToken cancellationToken)
        {
            if (_reports != null)
            {
                return _reports;
            }

            VersionedSaveLoadResult<QueueData> result =
                await _save.TryLoadAsync<QueueData>(_saveKey, SchemaVersion, cancellationToken);
            switch (result.Status)
            {
                case VersionedSaveLoadStatus.Succeeded:
                    _reports = result.Value?.Reports?.Where(report => report != null).ToList()
                        ?? new List<IAPPurchaseReport>();
                    break;
                case VersionedSaveLoadStatus.NotFound:
                    _reports = new List<IAPPurchaseReport>();
                    break;
                default:
                    throw new InvalidOperationException(
                        $"IAP report queue cannot be loaded: {result.Status}. {result.Error}".Trim());
            }

            return _reports;
        }

        [Serializable]
        private sealed class QueueData
        {
            public List<IAPPurchaseReport> Reports = new List<IAPPurchaseReport>();
        }
    }
}
