using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using WindowsFormsApp2.Automation.Models;

namespace WindowsFormsApp2.Automation.Interfaces
{
    public interface IAutomationRuleRepository
    {
        IReadOnlyList<AutomationRule> GetActiveRulesByTrigger(TriggerType triggerType);
        IReadOnlyList<AutomationRule> GetAllRules();
        void AddRule(AutomationRule rule);
        void SetRuleActive(int ruleId, bool isActive);
    }

    public interface IConditionEvaluator
    {
        bool Evaluate(AutomationRule rule, AutomationEvent automationEvent);
    }

    public interface IAutomationActionExecutor
    {
        ActionType SupportedAction { get; }
        Task ExecuteAsync(AutomationQueueJob job, CancellationToken cancellationToken);
    }

    public interface IAutomationQueueService
    {
        void Enqueue(AutomationQueueJob job);
        int PendingCount { get; }
        Task StartAsync(CancellationToken cancellationToken);
        Task StopAsync();
    }

    public interface IAutomationHistoryService
    {
        void Record(AutomationExecutionLog log);
        IReadOnlyList<AutomationExecutionLog> GetLogs(
            TriggerType? triggerType = null,
            bool? isSuccess = null,
            DateTime? startDate = null,
            DateTime? endDate = null);
    }

    public interface IAutomationRuleEngine
    {
        void PublishEvent(AutomationEvent automationEvent);
    }

    public interface IAutomationModuleBridge
    {
        void NotifyStockChanged(string branchOrSport, string itemName, int currentStock, int minimumStock);
        void NotifyAppointmentCreated(int appointmentId, string branch, string userName, DateTime appointmentDate);
        void NotifyMatchApproaching(int matchId, string branch, string homeTeam, string awayTeam, DateTime matchDate, string venueType);
        void NotifyWeatherUpdated(string city, string weatherCondition, double temperatureC, string relatedBranch = null, int? relatedMatchId = null);
    }
}