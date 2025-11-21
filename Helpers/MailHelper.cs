using System.Net;
using System.Net.Sockets;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Configuration;
using MimeKit;

namespace ValidusWeb.Helpers
{
    public static class MailHelper
    {
        public static async Task SendMailAsync(IConfiguration cfg, string to, string subject, string bodyHtml, CancellationToken ct = default)
        {
            var s = cfg.GetSection("EmailSettings");
            var host = s["SmtpServer"] ?? "";
            var port = int.TryParse(s["SmtpPort"], out var p) ? p : 465;
            var user = s["SenderEmail"] ?? "";      // validus@budget2ap.com
            var pass = s["SenderPassword"] ?? "";   // V@liDus2o25!

            var msg = new MimeMessage();
            msg.From.Add(new MailboxAddress("Validus System", user)); // From == auth user
            msg.To.Add(MailboxAddress.Parse(to));
            msg.Subject = subject;
            msg.Body = new BodyBuilder { HtmlBody = bodyHtml }.ToMessageBody();

            // 465 => implicit SSL, 587 => StartTls
            var tls = port == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls;

            // IPv4'e zorlamak bazı ağlarda zaman aşımını çözer
            var addrs = await Dns.GetHostAddressesAsync(host, ct);
            var ipv4 = Array.Find(addrs, a => a.AddressFamily == AddressFamily.InterNetwork)
                        ?? throw new Exception($"No IPv4 for {host}");

            using var client = new SmtpClient();
            client.Timeout = 60000;
            client.CheckCertificateRevocation = false;
            client.AuthenticationMechanisms.Remove("XOAUTH2"); // parola ile auth

            try
            {
                await client.ConnectAsync(host, port, tls, ct);
                await client.AuthenticateAsync(user, pass, ct);   // burada 535 vb. dönerse kimlik/şifre kontrol
                await client.SendAsync(msg, ct);
            }
            finally
            {
                if (client.IsConnected) await client.DisconnectAsync(true, ct);
            }
        }
    }
}
