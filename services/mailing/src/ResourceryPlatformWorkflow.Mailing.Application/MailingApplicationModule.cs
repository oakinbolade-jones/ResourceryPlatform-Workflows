using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp.Application;
using Volo.Abp.AutoMapper;
using Volo.Abp.Modularity;

namespace ResourceryPlatformWorkflow.Mailing;

[DependsOn(typeof(MailingDomainModule))]
[DependsOn(typeof(MailingApplicationContractsModule))]
[DependsOn(typeof(AbpDddApplicationModule))]
[DependsOn(typeof(AbpAutoMapperModule))]
public class MailingApplicationModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        var configuration = context.Services.GetConfiguration();

        var graphOptions = configuration.GetSection(MicrosoftGraphMailOptions.SectionName)
            .Get<MicrosoftGraphMailOptions>() ?? new MicrosoftGraphMailOptions();

        graphOptions.TenantId = Environment.GetEnvironmentVariable("MICROSOFTGRAPH__TENANTID")
            ?? Environment.GetEnvironmentVariable("MICROSOFTGRAPH_TENANTID")
            ?? Environment.GetEnvironmentVariable("TENANT__ID")
            ?? graphOptions.TenantId;
        graphOptions.ClientId = Environment.GetEnvironmentVariable("MICROSOFTGRAPH__CLIENTID")
            ?? Environment.GetEnvironmentVariable("MICROSOFTGRAPH_CLIENTID")
            ?? graphOptions.ClientId;
        graphOptions.ClientSecret = Environment.GetEnvironmentVariable("MICROSOFTGRAPH__CLIENTSECRET")
            ?? Environment.GetEnvironmentVariable("MICROSOFTGRAPH_CLIENTSECRET")
            ?? graphOptions.ClientSecret;
        graphOptions.SenderAddress = Environment.GetEnvironmentVariable("MICROSOFTGRAPH__SENDER")
            ?? Environment.GetEnvironmentVariable("MICROSOFTGRAPH_SENDER")
            ?? Environment.GetEnvironmentVariable("MICROSOFTGRAPH__SENDERADDRESS")
            ?? Environment.GetEnvironmentVariable("MICROSOFTGRAPH_SENDERADDRESS")
            ?? graphOptions.SenderAddress;

          
        context.Services.AddSingleton(Microsoft.Extensions.Options.Options.Create(graphOptions));

        context.Services.AddAutoMapperObjectMapper<MailingApplicationModule>();
        context.Services.AddTransient<IMailingTemplateService, MailingTemplateService>();
        context.Services.AddTransient<MicrosoftGraphMailDeliveryService>();
        context.Services.AddTransient<MailDeliveryService>();
        context.Services.AddTransient<IMailingAppService, MailingAppServiceImpl>();

        Configure<AbpAutoMapperOptions>(options =>
        {
            options.AddMaps<MailingApplicationModule>(true);
        });
    }
}
