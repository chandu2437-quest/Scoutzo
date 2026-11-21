using System.Net;
using System.Text;
using Scoutzo.Modules.Notifications.Contracts;

namespace Scoutzo.Modules.Notifications.Application;

/// <summary>
/// Scoutzo's email layout: a simple, single-column message that reads well on phones, in dark mode and in plain-text clients.
/// Inline styles only (email clients ignore stylesheets). Every piece of caller text is HTML-encoded.
/// </summary>
internal static class EmailTemplate
{
    private const string Accent = "#7c3aed";

    public static string Html(EmailMessage message)
    {
        var body = new StringBuilder();
        foreach (var paragraph in message.Paragraphs)
        {
            body.Append("<p style=\"margin:0 0 16px;font-size:16px;line-height:24px;color:#1f2937\">")
                .Append(Encode(paragraph))
                .Append("</p>");
        }

        if (message.Action is { } action)
        {
            var url = Encode(action.Url.AbsoluteUri);
            body.Append("<table role=\"presentation\" cellpadding=\"0\" cellspacing=\"0\" style=\"margin:24px 0\"><tr>")
                .Append($"<td style=\"border-radius:10px;background:{Accent}\">")
                .Append($"<a href=\"{url}\" style=\"display:inline-block;padding:12px 22px;font-size:16px;font-weight:600;color:#ffffff;text-decoration:none;border-radius:10px\">")
                .Append(Encode(action.Label))
                .Append("</a></td></tr></table>")
                .Append("<p style=\"margin:0 0 16px;font-size:13px;line-height:20px;color:#6b7280\">If the button doesn't work, copy this link into your browser:<br>")
                .Append($"<a href=\"{url}\" style=\"color:{Accent};word-break:break-all\">{url}</a></p>");
        }

        if (message.Footnote is { } footnote)
        {
            body.Append("<p style=\"margin:16px 0 0;font-size:13px;line-height:20px;color:#6b7280\">").Append(Encode(footnote)).Append("</p>");
        }

        return $"""
            <!doctype html>
            <html lang="en">
            <head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><meta name="color-scheme" content="light only"><title>{Encode(message.Subject)}</title></head>
            <body style="margin:0;padding:0;background:#f4f4f5;font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,Helvetica,Arial,sans-serif">
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="background:#f4f4f5"><tr><td align="center" style="padding:32px 16px">
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="max-width:520px">
            <tr><td style="padding:0 4px 16px;font-size:20px;font-weight:700;color:{Accent}">Scoutzo</td></tr>
            <tr><td style="background:#ffffff;border-radius:16px;padding:32px 28px">
            <h1 style="margin:0 0 20px;font-size:22px;line-height:30px;color:#111827">{Encode(message.Heading)}</h1>
            {body}
            </td></tr>
            <tr><td style="padding:16px 4px;font-size:12px;line-height:18px;color:#9ca3af">Scoutzo · Make your free time count · <a href="https://scoutzo.app" style="color:#9ca3af">scoutzo.app</a><br>You're receiving this because of your Scoutzo account.</td></tr>
            </table>
            </td></tr></table>
            </body>
            </html>
            """;
    }

    public static string Text(EmailMessage message)
    {
        var text = new StringBuilder();
        text.AppendLine(message.Heading).AppendLine();
        foreach (var paragraph in message.Paragraphs)
        {
            text.AppendLine(paragraph).AppendLine();
        }

        if (message.Action is { } action)
        {
            text.AppendLine($"{action.Label}: {action.Url.AbsoluteUri}").AppendLine();
        }

        if (message.Footnote is { } footnote)
        {
            text.AppendLine(footnote).AppendLine();
        }

        text.AppendLine("-- ").AppendLine("Scoutzo · Make your free time count · https://scoutzo.app");
        return text.ToString();
    }

    private static string Encode(string value) => WebUtility.HtmlEncode(value);
}
