using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Auth.OAuth2.Flows;
using Google.Apis.Util.Store;
using Google.Apis.Auth.OAuth2.Responses;

namespace Assignment.Utilities
{
    public static class EmailSender
    {
        public static async Task<bool> SendMail(IConfiguration configuration, string to, string subject, string html)
        {
            try
            {
                string email = configuration["GoogleMailer:Email"] ?? string.Empty;
                string appPassword = configuration["GoogleMailer:AppPassword"] ?? string.Empty;

                var message = new MimeMessage();
                message.From.Add(new MailboxAddress("", email));
                message.To.Add(new MailboxAddress("", to));
                message.Subject = subject;
                message.Body = new TextPart(MimeKit.Text.TextFormat.Html) { Text = html };

                using (var client = new SmtpClient())
                {
                    await client.ConnectAsync("smtp.gmail.com", 587, SecureSocketOptions.StartTls);
                    await client.AuthenticateAsync(email, appPassword);
                    await client.SendAsync(message);
                    await client.DisconnectAsync(true);
                }

                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Lỗi khi gửi email: {ex.Message}");
                return false;
            }
        }
    }
}