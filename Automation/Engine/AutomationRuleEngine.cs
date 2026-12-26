using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using WindowsFormsApp2.Automation.Interfaces;
using WindowsFormsApp2.Automation.Models;

namespace WindowsFormsApp2.Automation.Engine
{
    public sealed class ConditionEvaluator : IConditionEvaluator
    {
        public bool Evaluate(AutomationRule rule, AutomationEvent automationEvent)
        {
            if (rule.Conditions == null || rule.Conditions.Count == 0)
                return true;

            List<bool> results = rule.Conditions
                .Select(c => EvaluateSingle(c, automationEvent.Payload))
                .ToList();

            return rule.ConditionOperator == LogicalOperator.And
                ? results.All(r => r)
                : results.Any(r => r);
        }

        private static bool EvaluateSingle(RuleCondition condition, IDictionary<string, string> payload)
        {
            string actualRaw;
            if (string.IsNullOrWhiteSpace(condition.Field) ||
                !payload.TryGetValue(condition.Field, out actualRaw) ||
                actualRaw == null)
            {
                return false;
            }

            string actual = actualRaw.Trim();
            string expected = (condition.Value ?? string.Empty).Trim();
            string op = (condition.Operator ?? "==").Trim();

            double numActual;
            double numExpected;
            if (double.TryParse(actual, NumberStyles.Any, CultureInfo.InvariantCulture, out numActual) &&
                double.TryParse(expected, NumberStyles.Any, CultureInfo.InvariantCulture, out numExpected))
            {
                if (op == "==") return Math.Abs(numActual - numExpected) < 0.0001;
                if (op == "!=") return Math.Abs(numActual - numExpected) >= 0.0001;
                if (op == "<=") return numActual <= numExpected;
                if (op == ">=") return numActual >= numExpected;
                if (op == "<") return numActual < numExpected;
                if (op == ">") return numActual > numExpected;
                return false;
            }

            if (op == "==") return string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase);
            if (op == "!=") return !string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase);
            if (op == "contains") return actual.IndexOf(expected, StringComparison.OrdinalIgnoreCase) >= 0;

            return false;
        }
    }

    public sealed class AutomationRuleEngine : IAutomationRuleEngine
    {
        private readonly IAutomationRuleRepository _ruleRepository;
        private readonly IConditionEvaluator _conditionEvaluator;
        private readonly IAutomationQueueService _queueService;
        private readonly IAutomationHistoryService _historyService;

        public AutomationRuleEngine(
            IAutomationRuleRepository ruleRepository,
            IConditionEvaluator conditionEvaluator,
            IAutomationQueueService queueService,
            IAutomationHistoryService historyService)
        {
            if (ruleRepository == null) throw new ArgumentNullException(nameof(ruleRepository));
            if (conditionEvaluator == null) throw new ArgumentNullException(nameof(conditionEvaluator));
            if (queueService == null) throw new ArgumentNullException(nameof(queueService));
            if (historyService == null) throw new ArgumentNullException(nameof(historyService));

            _ruleRepository = ruleRepository;
            _conditionEvaluator = conditionEvaluator;
            _queueService = queueService;
            _historyService = historyService;
        }

        public void PublishEvent(AutomationEvent automationEvent)
        {
            if (automationEvent == null)
                throw new ArgumentNullException(nameof(automationEvent));

            IReadOnlyList<AutomationRule> activeRules = _ruleRepository.GetActiveRulesByTrigger(automationEvent.TriggerType);

            foreach (AutomationRule rule in activeRules)
            {
                bool matched = _conditionEvaluator.Evaluate(rule, automationEvent);
                if (!matched)
                {
                    _historyService.Record(new AutomationExecutionLog
                    {
                        JobId = Guid.NewGuid(),
                        RuleId = rule.Id,
                        RuleName = rule.Name,
                        TriggerType = automationEvent.TriggerType,
                        ConditionMatched = false,
                        ActionExecuted = null,
                        IsSuccess = true,
                        Details = "Koşullar sağlanmadı (Kaynak: " + automationEvent.SourceModule + ").",
                        ExecutedAt = DateTime.Now
                    });
                    continue;
                }

                AutomationQueueJob job = new AutomationQueueJob
                {
                    Rule = rule,
                    TriggerEvent = automationEvent,
                    Status = QueueJobStatus.Bekliyor,
                    CreatedAt = DateTime.Now
                };

                _queueService.Enqueue(job);
            }
        }
    }
}