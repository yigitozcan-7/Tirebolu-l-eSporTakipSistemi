using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Script.Serialization;
using MySql.Data.MySqlClient;
using WindowsFormsApp2.Automation.Interfaces;
using WindowsFormsApp2.Automation.Models;

namespace WindowsFormsApp2.Automation.Data
{
    public sealed class MySqlAutomationStorage : IAutomationRuleRepository, IAutomationHistoryService
    {
        private readonly string _connectionString;
        private readonly JavaScriptSerializer _serializer = new JavaScriptSerializer();

        public MySqlAutomationStorage(string connectionString)
        {
            if (string.IsNullOrWhiteSpace(connectionString))
                throw new ArgumentException("MySQL bağlantı dizesi boş olamaz.", nameof(connectionString));

            _connectionString = connectionString;
        }

        public void EnsureSchemaExists()
        {
            const string createRulesSql = @"
CREATE TABLE IF NOT EXISTS automation_rules (
    id INT AUTO_INCREMENT PRIMARY KEY,
    name VARCHAR(150) NOT NULL,
    is_active TINYINT(1) NOT NULL DEFAULT 1,
    trigger_type VARCHAR(64) NOT NULL,
    condition_operator VARCHAR(16) NOT NULL DEFAULT 'And',
    conditions_json LONGTEXT NOT NULL,
    action_type VARCHAR(64) NOT NULL,
    action_target VARCHAR(150) NULL,
    action_message TEXT NULL,
    max_retry_count INT NOT NULL DEFAULT 3,
    created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP
);";

            const string createLogsSql = @"
CREATE TABLE IF NOT EXISTS automation_execution_logs (
    id INT AUTO_INCREMENT PRIMARY KEY,
    job_id CHAR(36) NOT NULL,
    rule_id INT NOT NULL,
    rule_name VARCHAR(150) NOT NULL,
    trigger_type VARCHAR(64) NOT NULL,
    condition_matched TINYINT(1) NOT NULL,
    action_executed VARCHAR(64) NULL,
    is_success TINYINT(1) NOT NULL,
    details TEXT NULL,
    executed_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP
);";

            using (MySqlConnection conn = new MySqlConnection(_connectionString))
            {
                conn.Open();
                using (MySqlCommand cmd = new MySqlCommand(createRulesSql, conn))
                {
                    cmd.ExecuteNonQuery();
                }
                using (MySqlCommand cmd = new MySqlCommand(createLogsSql, conn))
                {
                    cmd.ExecuteNonQuery();
                }
            }
        }

        public IReadOnlyList<AutomationRule> GetActiveRulesByTrigger(TriggerType triggerType)
        {
            const string sql = @"
SELECT id, name, is_active, trigger_type, condition_operator, conditions_json,
       action_type, action_target, action_message, max_retry_count, created_at
FROM automation_rules
WHERE is_active = 1 AND trigger_type = @trigger_type
ORDER BY id ASC;";

            List<AutomationRule> list = new List<AutomationRule>();
            using (MySqlConnection conn = new MySqlConnection(_connectionString))
            {
                conn.Open();
                using (MySqlCommand cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@trigger_type", triggerType.ToString());
                    using (MySqlDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            list.Add(MapRule(reader));
                        }
                    }
                }
            }

            return list;
        }

        public IReadOnlyList<AutomationRule> GetAllRules()
        {
            const string sql = @"
SELECT id, name, is_active, trigger_type, condition_operator, conditions_json,
       action_type, action_target, action_message, max_retry_count, created_at
FROM automation_rules
ORDER BY id DESC;";

            List<AutomationRule> list = new List<AutomationRule>();
            using (MySqlConnection conn = new MySqlConnection(_connectionString))
            {
                conn.Open();
                using (MySqlCommand cmd = new MySqlCommand(sql, conn))
                using (MySqlDataReader reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        list.Add(MapRule(reader));
                    }
                }
            }

            return list;
        }

        public void AddRule(AutomationRule rule)
        {
            if (rule == null)
                throw new ArgumentNullException(nameof(rule));

            const string sql = @"
INSERT INTO automation_rules
    (name, is_active, trigger_type, condition_operator, conditions_json,
     action_type, action_target, action_message, max_retry_count, created_at)
VALUES
    (@name, @is_active, @trigger_type, @condition_operator, @conditions_json,
     @action_type, @action_target, @action_message, @max_retry_count, @created_at);";

            string json = _serializer.Serialize(rule.Conditions ?? new List<RuleCondition>());

            using (MySqlConnection conn = new MySqlConnection(_connectionString))
            {
                conn.Open();
                using (MySqlCommand cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@name", rule.Name ?? string.Empty);
                    cmd.Parameters.AddWithValue("@is_active", rule.IsActive ? 1 : 0);
                    cmd.Parameters.AddWithValue("@trigger_type", rule.TriggerType.ToString());
                    cmd.Parameters.AddWithValue("@condition_operator", rule.ConditionOperator.ToString());
                    cmd.Parameters.AddWithValue("@conditions_json", json);
                    cmd.Parameters.AddWithValue("@action_type", rule.ActionType.ToString());
                    cmd.Parameters.AddWithValue("@action_target", rule.ActionTarget ?? string.Empty);
                    cmd.Parameters.AddWithValue("@action_message", rule.ActionMessage ?? string.Empty);
                    cmd.Parameters.AddWithValue("@max_retry_count", Math.Max(1, rule.MaxRetryCount));
                    cmd.Parameters.AddWithValue("@created_at", rule.CreatedAt == default(DateTime) ? DateTime.Now : rule.CreatedAt);
                    cmd.ExecuteNonQuery();
                }
            }
        }

        public void SetRuleActive(int ruleId, bool isActive)
        {
            const string sql = "UPDATE automation_rules SET is_active = @is_active WHERE id = @id;";

            using (MySqlConnection conn = new MySqlConnection(_connectionString))
            {
                conn.Open();
                using (MySqlCommand cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@is_active", isActive ? 1 : 0);
                    cmd.Parameters.AddWithValue("@id", ruleId);
                    cmd.ExecuteNonQuery();
                }
            }
        }

        public void Record(AutomationExecutionLog log)
        {
            if (log == null)
                throw new ArgumentNullException(nameof(log));

            const string sql = @"
INSERT INTO automation_execution_logs
    (job_id, rule_id, rule_name, trigger_type, condition_matched,
     action_executed, is_success, details, executed_at)
VALUES
    (@job_id, @rule_id, @rule_name, @trigger_type, @condition_matched,
     @action_executed, @is_success, @details, @executed_at);";

            using (MySqlConnection conn = new MySqlConnection(_connectionString))
            {
                conn.Open();
                using (MySqlCommand cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@job_id", (log.JobId == Guid.Empty ? Guid.NewGuid() : log.JobId).ToString());
                    cmd.Parameters.AddWithValue("@rule_id", log.RuleId);
                    cmd.Parameters.AddWithValue("@rule_name", log.RuleName ?? string.Empty);
                    cmd.Parameters.AddWithValue("@trigger_type", log.TriggerType.ToString());
                    cmd.Parameters.AddWithValue("@condition_matched", log.ConditionMatched ? 1 : 0);
                    cmd.Parameters.AddWithValue("@action_executed", log.ActionExecuted.HasValue ? log.ActionExecuted.Value.ToString() : (object)DBNull.Value);
                    cmd.Parameters.AddWithValue("@is_success", log.IsSuccess ? 1 : 0);
                    cmd.Parameters.AddWithValue("@details", log.Details ?? string.Empty);
                    cmd.Parameters.AddWithValue("@executed_at", log.ExecutedAt == default(DateTime) ? DateTime.Now : log.ExecutedAt);
                    cmd.ExecuteNonQuery();
                }
            }
        }

        public IReadOnlyList<AutomationExecutionLog> GetLogs(
            TriggerType? triggerType = null,
            bool? isSuccess = null,
            DateTime? startDate = null,
            DateTime? endDate = null)
        {
            List<string> whereClauses = new List<string>();
            List<MySqlParameter> parameters = new List<MySqlParameter>();

            if (triggerType.HasValue)
            {
                whereClauses.Add("trigger_type = @trigger_type");
                parameters.Add(new MySqlParameter("@trigger_type", triggerType.Value.ToString()));
            }

            if (isSuccess.HasValue)
            {
                whereClauses.Add("is_success = @is_success");
                parameters.Add(new MySqlParameter("@is_success", isSuccess.Value ? 1 : 0));
            }

            if (startDate.HasValue)
            {
                whereClauses.Add("executed_at >= @start_date");
                parameters.Add(new MySqlParameter("@start_date", startDate.Value));
            }

            if (endDate.HasValue)
            {
                whereClauses.Add("executed_at <= @end_date");
                parameters.Add(new MySqlParameter("@end_date", endDate.Value));
            }

            string whereSql = whereClauses.Count > 0
                ? "WHERE " + string.Join(" AND ", whereClauses)
                : string.Empty;

            string sql = @"
SELECT id, job_id, rule_id, rule_name, trigger_type, condition_matched,
       action_executed, is_success, details, executed_at
FROM automation_execution_logs
" + whereSql + @"
ORDER BY executed_at DESC, id DESC
LIMIT 200;";

            List<AutomationExecutionLog> logs = new List<AutomationExecutionLog>();
            using (MySqlConnection conn = new MySqlConnection(_connectionString))
            {
                conn.Open();
                using (MySqlCommand cmd = new MySqlCommand(sql, conn))
                {
                    foreach (MySqlParameter p in parameters)
                    {
                        cmd.Parameters.Add(p);
                    }

                    using (MySqlDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            logs.Add(MapLog(reader));
                        }
                    }
                }
            }

            return logs.OrderByDescending(l => l.ExecutedAt).ToList();
        }

        private AutomationRule MapRule(MySqlDataReader reader)
        {
            string conditionsJson = reader["conditions_json"] == DBNull.Value
                ? "[]"
                : reader["conditions_json"].ToString();

            List<RuleCondition> conditions;
            try
            {
                conditions = _serializer.Deserialize<List<RuleCondition>>(conditionsJson) ?? new List<RuleCondition>();
            }
            catch
            {
                conditions = new List<RuleCondition>();
            }

            TriggerType trigger;
            Enum.TryParse(reader["trigger_type"].ToString(), out trigger);

            LogicalOperator logicOp;
            Enum.TryParse(reader["condition_operator"].ToString(), out logicOp);

            ActionType actionType;
            Enum.TryParse(reader["action_type"].ToString(), out actionType);

            return new AutomationRule
            {
                Id = Convert.ToInt32(reader["id"]),
                Name = reader["name"].ToString(),
                IsActive = Convert.ToInt32(reader["is_active"]) == 1,
                TriggerType = trigger,
                ConditionOperator = logicOp,
                Conditions = conditions,
                ActionType = actionType,
                ActionTarget = reader["action_target"] == DBNull.Value ? string.Empty : reader["action_target"].ToString(),
                ActionMessage = reader["action_message"] == DBNull.Value ? string.Empty : reader["action_message"].ToString(),
                MaxRetryCount = reader["max_retry_count"] == DBNull.Value ? 3 : Convert.ToInt32(reader["max_retry_count"]),
                CreatedAt = Convert.ToDateTime(reader["created_at"])
            };
        }

        private static AutomationExecutionLog MapLog(MySqlDataReader reader)
        {
            Guid jobId;
            if (!Guid.TryParse(reader["job_id"].ToString(), out jobId))
            {
                jobId = Guid.NewGuid();
            }

            TriggerType trigger;
            Enum.TryParse(reader["trigger_type"].ToString(), out trigger);

            ActionType? executedAction = null;
            if (reader["action_executed"] != DBNull.Value)
            {
                ActionType parsedAction;
                if (Enum.TryParse(reader["action_executed"].ToString(), out parsedAction))
                {
                    executedAction = parsedAction;
                }
            }

            return new AutomationExecutionLog
            {
                Id = Convert.ToInt32(reader["id"]),
                JobId = jobId,
                RuleId = Convert.ToInt32(reader["rule_id"]),
                RuleName = reader["rule_name"].ToString(),
                TriggerType = trigger,
                ConditionMatched = Convert.ToInt32(reader["condition_matched"]) == 1,
                ActionExecuted = executedAction,
                IsSuccess = Convert.ToInt32(reader["is_success"]) == 1,
                Details = reader["details"] == DBNull.Value ? string.Empty : reader["details"].ToString(),
                ExecutedAt = Convert.ToDateTime(reader["executed_at"])
            };
        }
    }
}

