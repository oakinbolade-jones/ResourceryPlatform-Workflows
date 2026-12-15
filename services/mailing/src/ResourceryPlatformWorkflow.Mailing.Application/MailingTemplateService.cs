using System.Collections.Generic;
using System.Reflection;
using System.IO;

namespace ResourceryPlatformWorkflow.Mailing;

public interface IMailingTemplateService
{
    string Render(string templateName, IReadOnlyDictionary<string, string> model);
}

public class MailingTemplateService : IMailingTemplateService
{
    private static readonly IReadOnlyDictionary<string, string> TemplateFiles =
        new Dictionary<string, string>
        {
            ["Login"] = "TEMPLATE_MAIL_LOGIN.html",
            ["Register"] = "TEMPLATE_MAIL_REGISTER.html",
            ["ManageProfile"] = "TEMPLATE_MAIL_MANAGEPROFILE.html",
            ["ResetPassword"] = "TEMPLATE_MAIL_RESETPASSWORD.html",
            ["ForgotPassword"] = "TEMPLATE_MAIL_FORGOTPASSWORD.html",
            ["TranscriptionStarted"] = "TEMPLATE_MAIL_TRANSCRIPTIONSTARTED.html",
            ["TranscriptionCompleted"] = "TEMPLATE_MAIL_TRANSCRIPTIONCOMPLETED.html",
            ["TranscriptionRoundUp"] = "TEMPLATE_MAIL_TRANSCRIPTIONROUNDUP.html",
            ["ChangePassword"] = "TEMPLATE_MAIL_CHANGEPASSWORD.html"
        };

    public string Render(string templateName, IReadOnlyDictionary<string, string> model)
    {
        if (!TemplateFiles.TryGetValue(templateName, out var fileName))
        {
            throw new KeyNotFoundException($"Mail template '{templateName}' was not found.");
        }

        var assembly = Assembly.GetExecutingAssembly();
        var resourceName = assembly.GetManifestResourceNames()
            .FirstOrDefault(name => name.EndsWith(".Templates." + fileName, StringComparison.Ordinal));

        if (resourceName == null)
        {
            resourceName = assembly.GetManifestResourceNames()
                .FirstOrDefault(name => name.EndsWith("." + fileName, StringComparison.Ordinal));
        }

        if (resourceName == null)
        {
            throw new FileNotFoundException($"Embedded mail template '{fileName}' was not found.", fileName);
        }

        using var stream = assembly.GetManifestResourceStream(resourceName);
        using var reader = new StreamReader(stream);
        var rendered = reader.ReadToEnd();

        foreach (var item in model)
        {
            rendered = rendered.Replace("{{" + item.Key + "}}", item.Value);
        }

        return rendered;
    }
}
