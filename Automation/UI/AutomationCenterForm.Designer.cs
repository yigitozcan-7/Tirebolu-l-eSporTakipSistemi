using System;
using System.Drawing;
using System.Windows.Forms;

namespace WindowsFormsApp2.Automation.UI
{
    partial class AutomationCenterForm
    {
        private System.ComponentModel.IContainer components = null;

        private SplitContainer splitMain;
        private GroupBox grpCreateRule;
        private Label lblRuleName;
        private TextBox txtRuleName;
        private CheckBox chkRuleActive;
        private Label lblTrigger;
        private ComboBox cmbTrigger;
        private Label lblConditionField;
        private TextBox txtConditionField;
        private Label lblConditionOperator;
        private ComboBox cmbConditionOperator;
        private Label lblConditionValue;
        private TextBox txtConditionValue;
        private Label lblLogicOperator;
        private ComboBox cmbLogicOperator;
        private Label lblActionType;
        private ComboBox cmbActionType;
        private Label lblActionTarget;
        private TextBox txtActionTarget;
        private Label lblActionMessage;
        private TextBox txtActionMessage;
        private Label lblMaxRetry;
        private NumericUpDown numMaxRetry;
        private Button btnAddRule;
        private Button btnRefreshAll;

        private GroupBox grpRules;
        private DataGridView dgvRules;
        private Button btnToggleRuleActive;

        private GroupBox grpLogs;
        private Label lblFilterTrigger;
        private ComboBox cmbFilterTrigger;
        private Label lblFilterStatus;
        private ComboBox cmbFilterStatus;
        private Button btnFilterLogs;
        private DataGridView dgvLogs;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        private void InitializeComponent()
        {
            this.splitMain = new SplitContainer();
            this.grpCreateRule = new GroupBox();
            this.lblRuleName = new Label();
            this.txtRuleName = new TextBox();
            this.chkRuleActive = new CheckBox();
            this.lblTrigger = new Label();
            this.cmbTrigger = new ComboBox();
            this.lblConditionField = new Label();
            this.txtConditionField = new TextBox();
            this.lblConditionOperator = new Label();
            this.cmbConditionOperator = new ComboBox();
            this.lblConditionValue = new Label();
            this.txtConditionValue = new TextBox();
            this.lblLogicOperator = new Label();
            this.cmbLogicOperator = new ComboBox();
            this.lblActionType = new Label();
            this.cmbActionType = new ComboBox();
            this.lblActionTarget = new Label();
            this.txtActionTarget = new TextBox();
            this.lblActionMessage = new Label();
            this.txtActionMessage = new TextBox();
            this.lblMaxRetry = new Label();
            this.numMaxRetry = new NumericUpDown();
            this.btnAddRule = new Button();
            this.btnRefreshAll = new Button();

            this.grpRules = new GroupBox();
            this.dgvRules = new DataGridView();
            this.btnToggleRuleActive = new Button();

            this.grpLogs = new GroupBox();
            this.lblFilterTrigger = new Label();
            this.cmbFilterTrigger = new ComboBox();
            this.lblFilterStatus = new Label();
            this.cmbFilterStatus = new ComboBox();
            this.btnFilterLogs = new Button();
            this.dgvLogs = new DataGridView();

            ((System.ComponentModel.ISupportInitialize)(this.splitMain)).BeginInit();
            this.splitMain.Panel1.SuspendLayout();
            this.splitMain.Panel2.SuspendLayout();
            this.splitMain.SuspendLayout();

            this.grpCreateRule.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.numMaxRetry)).BeginInit();
            this.grpRules.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.dgvRules)).BeginInit();
            this.grpLogs.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.dgvLogs)).BeginInit();
            this.SuspendLayout();

            // splitMain
            this.splitMain.Dock = DockStyle.Fill;
            this.splitMain.Orientation = Orientation.Horizontal;
            this.splitMain.SplitterDistance = 300;
            this.splitMain.Panel1.Controls.Add(this.grpCreateRule);
            this.splitMain.Panel1.Controls.Add(this.grpRules);
            this.splitMain.Panel2.Controls.Add(this.grpLogs);

            // grpCreateRule
            this.grpCreateRule.Text = "Yeni Otomasyon Kuralı";
            this.grpCreateRule.Location = new Point(10, 8);
            this.grpCreateRule.Size = new Size(470, 282);
            this.grpCreateRule.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Bottom;

            this.lblRuleName.Text = "Kural Adı:";
            this.lblRuleName.Location = new Point(12, 24);
            this.lblRuleName.AutoSize = true;

            this.txtRuleName.Location = new Point(115, 21);
            this.txtRuleName.Size = new Size(235, 23);

            this.chkRuleActive.Text = "Aktif";
            this.chkRuleActive.Checked = true;
            this.chkRuleActive.Location = new Point(365, 22);
            this.chkRuleActive.AutoSize = true;

            this.lblTrigger.Text = "Tetikleyici:";
            this.lblTrigger.Location = new Point(12, 54);
            this.lblTrigger.AutoSize = true;

            this.cmbTrigger.Location = new Point(115, 51);
            this.cmbTrigger.Size = new Size(235, 23);
            this.cmbTrigger.DropDownStyle = ComboBoxStyle.DropDownList;

            this.lblConditionField.Text = "Koşul Alanı:";
            this.lblConditionField.Location = new Point(12, 84);
            this.lblConditionField.AutoSize = true;

            this.txtConditionField.Location = new Point(115, 81);
            this.txtConditionField.Size = new Size(115, 23);

            this.cmbConditionOperator.Location = new Point(236, 81);
            this.cmbConditionOperator.Size = new Size(85, 23);
            this.cmbConditionOperator.DropDownStyle = ComboBoxStyle.DropDownList;

            this.txtConditionValue.Location = new Point(327, 81);
            this.txtConditionValue.Size = new Size(125, 23);

            this.lblConditionOperator.Text = "";
            this.lblConditionValue.Text = "";

            this.lblLogicOperator.Text = "Birleştirme:";
            this.lblLogicOperator.Location = new Point(12, 114);
            this.lblLogicOperator.AutoSize = true;

            this.cmbLogicOperator.Location = new Point(115, 111);
            this.cmbLogicOperator.Size = new Size(115, 23);
            this.cmbLogicOperator.DropDownStyle = ComboBoxStyle.DropDownList;

            this.lblMaxRetry.Text = "Tekrar Deneme:";
            this.lblMaxRetry.Location = new Point(240, 114);
            this.lblMaxRetry.AutoSize = true;

            this.numMaxRetry.Location = new Point(335, 111);
            this.numMaxRetry.Size = new Size(55, 23);
            this.numMaxRetry.Minimum = 1;
            this.numMaxRetry.Maximum = 10;
            this.numMaxRetry.Value = 3;

            this.lblActionType.Text = "Aksiyon:";
            this.lblActionType.Location = new Point(12, 144);
            this.lblActionType.AutoSize = true;

            this.cmbActionType.Location = new Point(115, 141);
            this.cmbActionType.Size = new Size(337, 23);
            this.cmbActionType.DropDownStyle = ComboBoxStyle.DropDownList;

            this.lblActionTarget.Text = "Hedef / Salon:";
            this.lblActionTarget.Location = new Point(12, 174);
            this.lblActionTarget.AutoSize = true;

            this.txtActionTarget.Location = new Point(115, 171);
            this.txtActionTarget.Size = new Size(337, 23);

            this.lblActionMessage.Text = "Mesaj / Detay:";
            this.lblActionMessage.Location = new Point(12, 204);
            this.lblActionMessage.AutoSize = true;

            this.txtActionMessage.Location = new Point(115, 201);
            this.txtActionMessage.Size = new Size(337, 23);

            this.btnAddRule.Text = "Kuralı Kaydet";
            this.btnAddRule.Location = new Point(115, 236);
            this.btnAddRule.Size = new Size(140, 32);

            this.btnRefreshAll.Text = "Listeleri Yenile";
            this.btnRefreshAll.Location = new Point(265, 236);
            this.btnRefreshAll.Size = new Size(187, 32);

            this.grpCreateRule.Controls.AddRange(new Control[] {
                this.lblRuleName, this.txtRuleName, this.chkRuleActive,
                this.lblTrigger, this.cmbTrigger,
                this.lblConditionField, this.txtConditionField, this.cmbConditionOperator, this.txtConditionValue,
                this.lblLogicOperator, this.cmbLogicOperator, this.lblMaxRetry, this.numMaxRetry,
                this.lblActionType, this.cmbActionType,
                this.lblActionTarget, this.txtActionTarget,
                this.lblActionMessage, this.txtActionMessage,
                this.btnAddRule, this.btnRefreshAll
            });

            // grpRules
            this.grpRules.Text = "Tanımlı Kurallar";
            this.grpRules.Location = new Point(490, 8);
            this.grpRules.Size = new Size(570, 282);
            this.grpRules.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;

            this.dgvRules.Location = new Point(12, 22);
            this.dgvRules.Size = new Size(546, 212);
            this.dgvRules.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
            this.dgvRules.ReadOnly = true;
            this.dgvRules.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            this.dgvRules.MultiSelect = false;
            this.dgvRules.AllowUserToAddRows = false;
            this.dgvRules.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

            this.btnToggleRuleActive.Text = "Seçili Kuralı Aktif / Pasif Yap";
            this.btnToggleRuleActive.Location = new Point(12, 240);
            this.btnToggleRuleActive.Size = new Size(220, 30);
            this.btnToggleRuleActive.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;

            this.grpRules.Controls.AddRange(new Control[] { this.dgvRules, this.btnToggleRuleActive });

            // grpLogs
            this.grpLogs.Text = "Otomasyon Çalışma Geçmişi (Loglar)";
            this.grpLogs.Dock = DockStyle.Fill;

            this.lblFilterTrigger.Text = "Tetikleyici:";
            this.lblFilterTrigger.Location = new Point(15, 26);
            this.lblFilterTrigger.AutoSize = true;

            this.cmbFilterTrigger.Location = new Point(85, 22);
            this.cmbFilterTrigger.Size = new Size(180, 23);
            this.cmbFilterTrigger.DropDownStyle = ComboBoxStyle.DropDownList;

            this.lblFilterStatus.Text = "Durum:";
            this.lblFilterStatus.Location = new Point(280, 26);
            this.lblFilterStatus.AutoSize = true;

            this.cmbFilterStatus.Location = new Point(332, 22);
            this.cmbFilterStatus.Size = new Size(140, 23);
            this.cmbFilterStatus.DropDownStyle = ComboBoxStyle.DropDownList;

            this.btnFilterLogs.Text = "Filtrele";
            this.btnFilterLogs.Location = new Point(485, 21);
            this.btnFilterLogs.Size = new Size(100, 25);

            this.dgvLogs.Location = new Point(15, 55);
            this.dgvLogs.Size = new Size(1045, 225);
            this.dgvLogs.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
            this.dgvLogs.ReadOnly = true;
            this.dgvLogs.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            this.dgvLogs.MultiSelect = false;
            this.dgvLogs.AllowUserToAddRows = false;
            this.dgvLogs.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

            this.grpLogs.Controls.AddRange(new Control[] {
                this.lblFilterTrigger, this.cmbFilterTrigger,
                this.lblFilterStatus, this.cmbFilterStatus,
                this.btnFilterLogs, this.dgvLogs
            });

            // AutomationCenterForm
            this.ClientSize = new Size(1070, 620);
            this.Text = "Çoklu Otomasyon Motoru — Kural ve Geçmiş Yönetimi";
            this.Controls.Add(this.splitMain);

            this.grpCreateRule.ResumeLayout(false);
            this.grpCreateRule.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this.numMaxRetry)).EndInit();
            this.grpRules.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)(this.dgvRules)).EndInit();
            this.grpLogs.ResumeLayout(false);
            this.grpLogs.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this.dgvLogs)).EndInit();

            this.splitMain.Panel1.ResumeLayout(false);
            this.splitMain.Panel2.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)(this.splitMain)).EndInit();
            this.splitMain.ResumeLayout(false);
            this.ResumeLayout(false);
        }
    }
}