using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using WindowsFormsApp2.Automation.Interfaces;
using WindowsFormsApp2.Automation.Models;

namespace WindowsFormsApp2.Automation.Queue
{
    public sealed class NotificationActionExecutor : IAutomationActionExecutor
    {
        public ActionType SupportedAction
        {
            get { return ActionType.BildirimOlustur; }
        }

        public Task ExecuteAsync(AutomationQueueJob job, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            string message = string.IsNullOrWhiteSpace(job.Rule.ActionMessage)
                ? "[" + job.Rule.Name + "] bildirimi oluşturuldu."
                : job.Rule.ActionMessage;

            System.Diagnostics.Debug.WriteLine("[BİLDİRİM -> " + job.Rule.ActionTarget + "]: " + message);
            return Task.FromResult(0);
        }
    }

    public sealed class MatchVenueActionExecutor : IAutomationActionExecutor
    {
        public ActionType SupportedAction
        {
            get { return ActionType.MaciKapaliSalonaAl; }
        }

        public Task ExecuteAsync(AutomationQueueJob job, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            string targetHall = string.IsNullOrWhiteSpace(job.Rule.ActionTarget)
                ? "Kapalı Spor Salonu"
                : job.Rule.ActionTarget;

            job.TriggerEvent.Payload["GuncelSalon"] = targetHall;
            job.TriggerEvent.Payload["SalonDegisti"] = "true";
            System.Diagnostics.Debug.WriteLine("[MAÇ AKTARIMI]: '" + job.Rule.Name + "' -> " + targetHall);
            return Task.FromResult(0);
        }
    }

    public sealed class AdminAlertActionExecutor : IAutomationActionExecutor
    {
        public ActionType SupportedAction
        {
            get { return ActionType.YoneticiyeUyariGonder; }
        }

        public Task ExecuteAsync(AutomationQueueJob job, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            string alert = string.IsNullOrWhiteSpace(job.Rule.ActionMessage)
                ? "Yönetici uyarısı: " + job.Rule.Name
                : job.Rule.ActionMessage;

            System.Diagnostics.Debug.WriteLine("[YÖNETİCİ UYARISI]: " + alert);
            return Task.FromResult(0);
        }
    }

    public sealed class LogActionExecutor : IAutomationActionExecutor
    {
        public ActionType SupportedAction
        {
            get { return ActionType.LogYaz; }
        }

        public Task ExecuteAsync(AutomationQueueJob job, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            System.Diagnostics.Debug.WriteLine("[LOG]: Kural '" + job.Rule.Name + "' çalıştı.");
            return Task.FromResult(0);
        }
    }

    public sealed class AutomationQueueService : IAutomationQueueService
    {
        private readonly ConcurrentQueue<AutomationQueueJob> _queue = new ConcurrentQueue<AutomationQueueJob>();
        private readonly Dictionary<ActionType, IAutomationActionExecutor> _executors;
        private readonly IAutomationHistoryService _historyService;
        private readonly SemaphoreSlim _signal = new SemaphoreSlim(0);

        private CancellationTokenSource _workerCts;
        private Task _workerTask;

        public AutomationQueueService(
            IEnumerable<IAutomationActionExecutor> executors,
            IAutomationHistoryService historyService)
        {
            if (executors == null) throw new ArgumentNullException(nameof(executors));
            if (historyService == null) throw new ArgumentNullException(nameof(historyService));

            _executors = executors.ToDictionary(e => e.SupportedAction, e => e);
            _historyService = historyService;
        }

        public int PendingCount
        {
            get { return _queue.Count; }
        }

        public void Enqueue(AutomationQueueJob job)
        {
            if (job == null)
                throw new ArgumentNullException(nameof(job));

            job.Status = QueueJobStatus.Bekliyor;
            _queue.Enqueue(job);
            _signal.Release();
        }

        public Task StartAsync(CancellationToken cancellationToken)
        {
            if (_workerTask != null && !_workerTask.IsCompleted)
                return Task.FromResult(0);

            _workerCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            _workerTask = Task.Run(() => ProcessLoopAsync(_workerCts.Token), _workerCts.Token);
            return Task.FromResult(0);
        }

        public async Task StopAsync()
        {
            if (_workerCts == null || _workerTask == null)
                return;

            _workerCts.Cancel();
            try
            {
                await _workerTask.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                _workerCts.Dispose();
                _workerCts = null;
                _workerTask = null;
            }
        }

        private async Task ProcessLoopAsync(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    await _signal.WaitAsync(token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }

                AutomationQueueJob job;
                if (!_queue.TryDequeue(out job) || job == null)
                    continue;

                await ExecuteWithRetryAsync(job, token).ConfigureAwait(false);
            }
        }

        private async Task ExecuteWithRetryAsync(AutomationQueueJob job, CancellationToken token)
        {
            IAutomationActionExecutor executor;
            if (!_executors.TryGetValue(job.Rule.ActionType, out executor))
            {
                job.Status = QueueJobStatus.Hatali;
                job.LastError = "'" + job.Rule.ActionType + "' için aksiyon yürütücüsü bulunamadı.";
                _historyService.Record(BuildLog(job, false, job.LastError));
                return;
            }

            int maxAttempts = Math.Max(1, job.Rule.MaxRetryCount);

            for (int attempt = 1; attempt <= maxAttempts; attempt++)
            {
                token.ThrowIfCancellationRequested();
                job.Status = QueueJobStatus.Calisiyor;
                job.RetryCount = attempt - 1;

                try
                {
                    await executor.ExecuteAsync(job, token).ConfigureAwait(false);
                    job.Status = QueueJobStatus.Tamamlandi;
                    job.LastError = null;

                    _historyService.Record(BuildLog(
                        job,
                        true,
                        "Aksiyon '" + job.Rule.ActionType + "' " + attempt + "/" + maxAttempts + " denemede tamamlandı."));
                    return;
                }
                catch (Exception ex)
                {
                    if (ex is OperationCanceledException)
                        throw;

                    job.LastError = ex.Message;
                    if (attempt < maxAttempts)
                    {
                        await Task.Delay(TimeSpan.FromMilliseconds(250 * attempt), token).ConfigureAwait(false);
                    }
                }
            }

            job.Status = QueueJobStatus.Hatali;
            _historyService.Record(BuildLog(
                job,
                false,
                "Aksiyon " + maxAttempts + " deneme sonunda başarısız oldu. Hata: " + job.LastError));
        }

        private static AutomationExecutionLog BuildLog(AutomationQueueJob job, bool isSuccess, string details)
        {
            return new AutomationExecutionLog
            {
                JobId = job.JobId,
                RuleId = job.Rule.Id,
                RuleName = job.Rule.Name,
                TriggerType = job.TriggerEvent.TriggerType,
                ConditionMatched = true,
                ActionExecuted = job.Rule.ActionType,
                IsSuccess = isSuccess,
                Details = details,
                ExecutedAt = DateTime.Now
            };
        }
    }
}