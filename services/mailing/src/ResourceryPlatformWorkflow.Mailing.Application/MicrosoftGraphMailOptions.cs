namespace ResourceryPlatformWorkflow.Mailing;

public class MicrosoftGraphMailOptions
{
    public const string SectionName = "MicrosoftGraph";

    public string TenantId { get; set; } = string.Empty;
    public string ClientId { get; set; } = string.Empty;
    public string ClientSecret { get; set; } = string.Empty;
    public string SenderAddress { get; set; } = string.Empty;
    public bool SaveToSentItems { get; set; } = false;
}
