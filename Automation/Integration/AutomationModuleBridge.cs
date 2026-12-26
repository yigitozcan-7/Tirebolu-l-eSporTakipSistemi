using System;
using System.Collections.Generic;
using System.Globalization;
using WindowsFormsApp2.Automation.Interfaces;
using WindowsFormsApp2.Automation.Models;

namespace WindowsFormsApp2.Automation.Integration
{
    public sealed class AutomationModuleBridge : IAutomationModuleBridge
    {
        private readonly IAutomationRuleEngine _ruleEngine;

        public AutomationModuleBridge(IAutomationRuleEngine ruleEngine)
        {
            if (ruleEngine == null)
                throw new ArgumentNullException(nameof(ruleEngine));

            _ruleEngine = ruleEngine;
        }

        public void NotifyStockChanged(string branchOrSport, string itemName, int currentStock, int minimumStock)
        {
            AutomationEvent ev = new AutomationEvent
            {
                TriggerType = TriggerType.StokAzaldi,
                SourceModule = "StokYonetimi",
                OccurredAt = DateTime.Now,
                Payload = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    { "BransVeyaSpor", branchOrSport ?? string.Empty },
                    { "MalzemeAdi", itemName ?? string.Empty },
                    { "MevcutStok", currentStock.ToString(CultureInfo.InvariantCulture) },
                    { "MinimumStok", minimumStock.ToString(CultureInfo.InvariantCulture) },
                    { "KritikSeviyeAltinda", (currentStock <= minimumStock).ToString().ToLowerInvariant() }
                }
            };

            _ruleEngine.PublishEvent(ev);
        }

        public void NotifyAppointmentCreated(int appointmentId, string branch, string userName, DateTime appointmentDate)
        {
            AutomationEvent ev = new AutomationEvent
            {
                TriggerType = TriggerType.RandevuOlusturuldu,
                SourceModule = "RandevuYonetimi",
                OccurredAt = DateTime.Now,
                Payload = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    { "RandevuId", appointmentId.ToString(CultureInfo.InvariantCulture) },
                    { "Brans", branch ?? string.Empty },
                    { "KullaniciAdi", userName ?? string.Empty },
                    { "RandevuTarihi", appointmentDate.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) }
                }
            };

            _ruleEngine.PublishEvent(ev);
        }

        public void NotifyMatchApproaching(int matchId, string branch, string homeTeam, string awayTeam, DateTime matchDate, string venueType)
        {
            AutomationEvent ev = new AutomationEvent
            {
                TriggerType = TriggerType.MacTarihiYaklasti,
                SourceModule = "MacYonetimi",
                OccurredAt = DateTime.Now,
                Payload = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    { "MacId", matchId.ToString(CultureInfo.InvariantCulture) },
                    { "Brans", branch ?? string.Empty },
                    { "EvSahibi", homeTeam ?? string.Empty },
                    { "MisafirTakim", awayTeam ?? string.Empty },
                    { "MacTarihi", matchDate.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) },
                    { "SahaTipi", venueType ?? string.Empty },
                    { "KalanSaat", Math.Round((matchDate - DateTime.Now).TotalHours, 1).ToString(CultureInfo.InvariantCulture) }
                }
            };

            _ruleEngine.PublishEvent(ev);
        }

        public void NotifyWeatherUpdated(string city, string weatherCondition, double temperatureC, string relatedBranch = null, int? relatedMatchId = null)
        {
            AutomationEvent ev = new AutomationEvent
            {
                TriggerType = TriggerType.HavaDurumuDegisti,
                SourceModule = "HavaDurumuServisi",
                OccurredAt = DateTime.Now,
                Payload = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    { "Sehir", city ?? string.Empty },
                    { "HavaDurumu", weatherCondition ?? string.Empty },
                    { "SicaklikC", temperatureC.ToString(CultureInfo.InvariantCulture) },
                    { "IlgiliBrans", relatedBranch ?? string.Empty },
                    { "IlgiliMacId", relatedMatchId.HasValue ? relatedMatchId.Value.ToString(CultureInfo.InvariantCulture) : string.Empty }
                }
            };

            _ruleEngine.PublishEvent(ev);
        }
    }
}