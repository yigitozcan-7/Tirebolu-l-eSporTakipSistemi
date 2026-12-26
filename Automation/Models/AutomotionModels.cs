using System;
using System.Collections.Generic;

namespace WindowsFormsApp2.Automation.Models
{
    public enum TriggerType
    {
        StokAzaldi,
        RandevuOlusturuldu,
        MacTarihiYaklasti,
        HavaDurumuDegisti
    }

    public enum LogicalOperator
    {
        And,
        Or
    }

    public enum ActionType
    {
        BildirimOlustur,
        MaciKapaliSalonaAl,
        YoneticiyeUyariGonder,
        LogYaz
    }

    public enum QueueJobStatus
    {
        Bekliyor,
        Calisiyor,
        Tamamlandi,
        Hatali
    }

    public sealed class AutomationEvent
    {
        public TriggerType TriggerType { get; set; }
        public string SourceModule { get; set; }
        public DateTime OccurredAt { get; set; }
        public Dictionary<string, string> Payload { get; set; }

        public AutomationEvent()
        {
            SourceModule = string.Empty;
            OccurredAt = DateTime.Now;
            Payload = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }
    }
       
    public sealed class RuleCondition
    {
        public string Field { get; set; }
        public string Operator { get; set; }
        public string Value { get; set; }

        public RuleCondition()
        {
            Field = string.Empty;
            Operator = "==";
            Value = string.Empty;
        }
    }

    public sealed class AutomationRule
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public bool IsActive { get; set; }
        public TriggerType TriggerType { get; set; }
        public LogicalOperator ConditionOperator { get; set; }
        public List<RuleCondition> Conditions { get; set; }
        public ActionType ActionType { get; set; }
        public string ActionTarget { get; set; }
        public string ActionMessage { get; set; }
        public int MaxRetryCount { get; set; }
        public DateTime CreatedAt { get; set; }

        public AutomationRule()
        {
            Name = string.Empty;
            IsActive = true;
            ConditionOperator = LogicalOperator.And;
            Conditions = new List<RuleCondition>();
            ActionTarget = string.Empty;
            ActionMessage = string.Empty;
            MaxRetryCount = 3;
            CreatedAt = DateTime.Now;
        }
    }

    public sealed class AutomationQueueJob
    {
        public Guid JobId { get; set; }
        public AutomationRule Rule { get; set; }
        public AutomationEvent TriggerEvent { get; set; }
        public QueueJobStatus Status { get; set; }
        public int RetryCount { get; set; }
        public DateTime CreatedAt { get; set; }
        public string LastError { get; set; }

        public AutomationQueueJob()
        {
            JobId = Guid.NewGuid();
            Rule = new AutomationRule();
            TriggerEvent = new AutomationEvent();
            Status = QueueJobStatus.Bekliyor;
            CreatedAt = DateTime.Now;
        }
    }

    public sealed class AutomationExecutionLog
    {
        public int Id { get; set; }
        public Guid JobId { get; set; }
        public int RuleId { get; set; }
        public string RuleName { get; set; }
        public TriggerType TriggerType { get; set; }
        public bool ConditionMatched { get; set; }
        public ActionType? ActionExecuted { get; set; }
        public bool IsSuccess { get; set; }
        public string Details { get; set; }
        public DateTime ExecutedAt { get; set; }

        public AutomationExecutionLog()
        {
            RuleName = string.Empty;
            Details = string.Empty;
            ExecutedAt = DateTime.Now;
        }
    }
}