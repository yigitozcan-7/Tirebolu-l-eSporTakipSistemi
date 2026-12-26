using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using WindowsFormsApp2.Automation.Interfaces;
using WindowsFormsApp2.Automation.Models;

namespace WindowsFormsApp2.Automation.UI
{
    public sealed partial class AutomationCenterForm : Form
    {
        private readonly IAutomationRuleRepository _ruleRepository;
        private readonly IAutomationHistoryService _historyService;

        public AutomationCenterForm(
            IAutomationRuleRepository ruleRepository,
            IAutomationHistoryService historyService)
        {
            if (ruleRepository == null) throw new ArgumentNullException(nameof(ruleRepository));
            if (historyService == null) throw new ArgumentNullException(nameof(historyService));

            _ruleRepository = ruleRepository;
            _historyService = historyService;

            InitializeComponent();
            BindCombosAndEvents();
            LoadRules();
            LoadLogs();
        }

        private void BindCombosAndEvents()
        {
            cmbTrigger.DataSource = Enum.GetValues(typeof(TriggerType));
            cmbConditionOperator.DataSource = new List<string> { "==", "!=", "<", "<=", ">", ">=", "contains" };
            cmbLogicOperator.DataSource = Enum.GetValues(typeof(LogicalOperator));
            cmbActionType.DataSource = Enum.GetValues(typeof(ActionType));

            txtConditionField.Text = "MevcutStok";
            txtConditionValue.Text = "5";
            txtActionTarget.Text = "Yönetici";
            txtActionMessage.Text = "Otomasyon kuralı tetiklendi.";

            List<string> triggerFilters = new List<string> { "Tümü" };
            triggerFilters.AddRange(Enum.GetNames(typeof(TriggerType)));
            cmbFilterTrigger.DataSource = triggerFilters;

            cmbFilterStatus.DataSource = new List<string> { "Tümü", "Başarılı", "Hatalı" };

            btnAddRule.Click +=                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                      
            btnToggleRuleActive.Click += BtnToggleRuleActive_Click;
            btnFilterLogs.Click += BtnFilterLogs_Click;
            btnRefreshAll.Click += BtnRefreshAll_Click;
        }

        private void BtnAddRule_Click(object sender, EventArgs e)
        {
            string ruleName = txtRuleName.Text.Trim();
            if (string.IsNullOrWhiteSpace(ruleName))
            {
                MessageBox.Show("Lütfen bir kural adı girin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtRuleName.Focus();
                return;
            }

            List<RuleCondition> conditions = new List<RuleCondition>();
            if (!string.IsNullOrWhiteSpace(txtConditionField.Text))
            {
                conditions.Add(new RuleCondition
                {
                    Field = txtConditionField.Text.Trim(),
                    Operator = cmbConditionOperator.SelectedItem != null ? cmbConditionOperator.SelectedItem.ToString() : "==",
                    Value = txtConditionValue.Text.Trim()
                });
            }

            AutomationRule rule = new AutomationRule
            {
                Name = ruleName,
                IsActive = chkRuleActive.Checked,
                TriggerType = (TriggerType)cmbTrigger.SelectedItem,
                ConditionOperator = (LogicalOperator)cmbLogicOperator.SelectedItem,
                Conditions = conditions,
                ActionType = (ActionType)cmbActionType.SelectedItem,
                ActionTarget = txtActionTarget.Text.Trim(),
                ActionMessage = txtActionMessage.Text.Trim(),
                MaxRetryCount = (int)numMaxRetry.Value,
                CreatedAt = DateTime.Now
            };

            try
            {
                _ruleRepository.AddRule(rule);
                txtRuleName.Clear();
                LoadRules();
                MessageBox.Show("Otomasyon kuralı kaydedildi.", "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Kural kaydedilirken hata oluştu: " + ex.Message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnToggleRuleActive_Click(object sender, EventArgs e)
        {
            if (dgvRules.CurrentRow == null || !(dgvRules.CurrentRow.DataBoundItem is AutomationRule selectedRule))
            {
                MessageBox.Show("Lütfen listeden bir kural seçin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                _ruleRepository.SetRuleActive(selectedRule.Id, !selectedRule.IsActive);
                LoadRules();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Kural durumu güncellenemedi: " + ex.Message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnFilterLogs_Click(object sender, EventArgs e)
        {
            LoadLogs();
        }

        private void BtnRefreshAll_Click(object sender, EventArgs e)
        {
            LoadRules();
            LoadLogs();
        }

        public void LoadRules()
        {
            try
            {
                IReadOnlyList<AutomationRule> rules = _ruleRepository.GetAllRules();
                dgvRules.DataSource = rules.ToList();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Kurallar yüklenirken hata oluştu: " + ex.Message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        public void LoadLogs()
        {
            try
            {
                TriggerType? triggerFilter = null;
                if (cmbFilterTrigger.SelectedItem != null && cmbFilterTrigger.SelectedItem.ToString() != "Tümü")
                {
                    TriggerType parsedTrigger;
                    if (Enum.TryParse(cmbFilterTrigger.SelectedItem.ToString(), out parsedTrigger))
                    {
                        triggerFilter = parsedTrigger;
                    }
                }

                bool? statusFilter = null;
                string selectedStatus = cmbFilterStatus.SelectedItem != null ? cmbFilterStatus.SelectedItem.ToString() : "Tümü";
                if (selectedStatus == "Başarılı")
                    statusFilter = true;
                else if (selectedStatus == "Hatalı")
                    statusFilter = false;

                IReadOnlyList<AutomationExecutionLog> logs = _historyService.GetLogs(triggerFilter, statusFilter);
                dgvLogs.DataSource = logs.ToList();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Geçmiş kayıtları yüklenirken hata oluştu: " + ex.Message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}