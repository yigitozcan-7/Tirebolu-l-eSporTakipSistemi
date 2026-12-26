using System;
using System.CodeDom.Compiler;
using WindowsFormsApp2.Automation.Data;
using WindowsFormsApp2.Automation.Engine;
using WindowsFormsApp2.Automation.Interfaces;
using WindowsFormsApp2.Automation.Models;
using WindowsFormsApp2.Automation.Queue;
using WindowsFormsApp2.Automation.UI;

namespace WindowsFormsApp2.Automation.Integration
{
    public sealed class AutomationBootstrapper : IDisposable
    {
        public IAutomationRuleRepository RuleRepository { get; }
        public IAutomationHistoryService HistoryService { get; }
        public IAutomationQueueService QueueService { get; }
        public IAutomationRuleEngine RuleEngine { get; }
        public IAutomationModuleBridge ModuleBridge { get; }

        public AutomationBootstrapper(string connectionString, bool ensureSchema = true)
        {
            MySqlAutomationStorage storage = new MySqlAutomationStorage(connectionString);
            if (ensureSchema)
            {
                storage.EnsureSchemaExists();
            }

            RuleRepository = storage;
            HistoryService = storage;

            var executors = new IAutomationActionExecutor[] { };
            QueueService = new AutomationQueueService(executors, HistoryService);
            IConditionEvaluator conditionEvaluator = new PassThroughConditionEvaluator();
            RuleEngine = new AutomationRuleEngine(RuleRepository, conditionEvaluator, QueueService, HistoryService);
            ModuleBridge = new AutomationModuleBridge(RuleEngine);
        }

        public AutomationCenterForm CreateCenterForm()
        {
            return new AutomationCenterForm(RuleRepository, HistoryService);
        }

        public void Dispose()
        {
            if (QueueService is IDisposable disposableQueue)
            {
                disposableQueue.Dispose();
            }
        }
        internal sealed class PassThroughConditionEvaluator : IConditionEvaluator
        {
            public bool Evaluate(AutomationRule rule, AutomationEvent automationEvent)
            {
                return true;
            }
        }
    }
}