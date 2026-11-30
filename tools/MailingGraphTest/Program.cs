using Azure.Identity;
using Microsoft.Graph;
using Microsoft.Graph.Models;

var tenantId = Environment.GetEnvironmentVariable("MICROSOFTGRAPH__TENANTID")
    ?? "c60b9999-7d74-45e3-a02a-d6ff374a0528";
var clientId = args.ElementAtOrDefault(0) ?? throw new InvalidOperationException("Client ID argument is required.");
var clientSecret = args.ElementAtOrDefault(1) ?? throw new InvalidOperationException("Client secret argument is required.");
var sender = args.ElementAtOrDefault(2) ?? "oakinbolade-jones@ecowas.int";
var recipient = args.ElementAtOrDefault(3) ?? "oakinbolade-jones@ecowas.int";

var credential = new ClientSecretCredential(tenantId, clientId, clientSecret);
var graph = new GraphServiceClient(credential, ["https://graph.microsoft.com/.default"]);

var message = new Message
{
    Subject = "Microsoft Graph Test - SmartServe",
    Body = new ItemBody
    {
        ContentType = BodyType.Html,
        Content = "<html><body style='font-family:Arial'><h2 style='color:#198754'>Microsoft Graph Test</h2><p>This is a test email sent by the SmartServe Mailing service.</p></body></html>"
    },
    ToRecipients =
    [
        new Recipient { EmailAddress = new EmailAddress { Address = recipient } }
    ]
};

await graph.Users[sender].SendMail.PostAsync(new Microsoft.Graph.Users.Item.SendMail.SendMailPostRequestBody
{
    Message = message,
    SaveToSentItems = true
});

Console.WriteLine($"SUCCESS sent to {recipient} from {sender}");
