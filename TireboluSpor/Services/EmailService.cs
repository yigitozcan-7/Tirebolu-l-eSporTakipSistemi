using System.Net;
using System.Net.Mail;

namespace TireboluSpor.Services;

public class EmailService
{
    private readonly IConfiguration _config;
    private readonly ILogger<EmailService> _logger;

    public EmailService(IConfiguration config, ILogger<EmailService> logger)
    {
        _config = config;
        _logger = logger;
    }

    public bool YapilandirildiMi =>
        !string.IsNullOrWhiteSpace(_config["Smtp:Host"]) &&
        !string.IsNullOrWhiteSpace(_config["Smtp:User"]) &&
        !string.IsNullOrWhiteSpace(_config["Smtp:Password"]);

    public async Task<bool> GonderAsync(string aliciEmail, string konu, string htmlIcerik)
    {
        aliciEmail = (aliciEmail ?? "").Trim();
        if (string.IsNullOrWhiteSpace(aliciEmail))
        {
            _logger.LogWarning("Alıcı e-posta boş olduğu için gönderilemedi. Konu: {Konu}", konu);
            return false;
        }

        if (!YapilandirildiMi)
        {
            _logger.LogWarning("SMTP ayarları eksik olduğu için e-posta gönderilemedi: {Email}", aliciEmail);
            return false;
        }

        try
        {
            var host = _config["Smtp:Host"]!;
            var port = int.TryParse(_config["Smtp:Port"], out var p) ? p : 587;
            var user = _config["Smtp:User"]!;
            var password = _config["Smtp:Password"]!.Replace(" ", "");
            var fromEmail = string.IsNullOrWhiteSpace(_config["Smtp:FromEmail"]) ? user : _config["Smtp:FromEmail"]!;
            var fromName = string.IsNullOrWhiteSpace(_config["Smtp:FromName"]) ? "Tirebolu Spor" : _config["Smtp:FromName"]!;

            _logger.LogInformation("E-posta gönderiliyor -> Alıcı: {Email} | Konu: {Konu}", aliciEmail, konu);

            using var message = new MailMessage
            {
                From = new MailAddress(fromEmail, fromName),
                Subject = konu,
                Body = htmlIcerik,
                IsBodyHtml = true
            };
            message.To.Add(new MailAddress(aliciEmail));

            using var client = new SmtpClient(host, port)
            {
                EnableSsl = true,
                UseDefaultCredentials = false,
                Credentials = new NetworkCredential(user, password),
                Timeout = 15000
            };

            await client.SendMailAsync(message);
            _logger.LogInformation("E-posta başarıyla gönderildi -> Alıcı: {Email} | Konu: {Konu}", aliciEmail, konu);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "E-posta gönderimi başarısız oldu: {Email}", aliciEmail);
            return false;
        }
    }
}