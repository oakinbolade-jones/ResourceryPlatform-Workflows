using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;

namespace ResourceryPlatformWorkflow.Workflow.Transcriptions;

public class TranscriptionDistributionAppService(
    IRepository<TranscriptionDistribution, Guid> repository,
    IRepository<Transcription, Guid> transcriptionRepository,
    ITranscriptionMailService transcriptionMailService
) : WorkflowAppService, ITranscriptionDistributionAppService
{
    [Authorize]
    public async Task<TranscriptionDistributionDto> GetAsync(Guid id)
    {
        var entity = await repository.GetAsync(id);
        return Map(entity);
    }

    [AllowAnonymous]
    public async Task<List<TranscriptionDistributionDto>> GetListAsync()
    {
        var queryable = await repository.GetQueryableAsync();
        var items = await AsyncExecuter.ToListAsync(queryable.OrderBy(x => x.Surname).ThenBy(x => x.FirstName));
        return items.Select(Map).ToList();
    }

    [Authorize]
    public async Task<TranscriptionDistributionDto> CreateAsync(CreateUpdateTranscriptionDistributionDto input)
    {
        Check.NotNull(input, nameof(input));
        var entity = new TranscriptionDistribution(GuidGenerator.Create(), input.Email, input.FirstName, input.Surname, input.PhoneNumber, input.ReceivesCompletionNotification);
        await repository.InsertAsync(entity, autoSave: true);
        return Map(entity);
    }

    [Authorize]
    public async Task<TranscriptionDistributionDto> UpdateAsync(Guid id, CreateUpdateTranscriptionDistributionDto input)
    {
        Check.NotNull(input, nameof(input));
        var entity = await repository.GetAsync(id);
        entity.SetEmail(input.Email);
        entity.SetFirstName(input.FirstName);
        entity.SetSurname(input.Surname);
        entity.SetPhoneNumber(input.PhoneNumber);
        entity.SetReceivesCompletionNotification(input.ReceivesCompletionNotification);
        await repository.UpdateAsync(entity, autoSave: true);
        return Map(entity);
    }

    [Authorize]
    public Task DeleteAsync(Guid id) => repository.DeleteAsync(id);

    [AllowAnonymous]
    public async Task ShareAsync(ShareTranscriptionDto input)
    {
        Check.NotNull(input, nameof(input));
        var transcription = await transcriptionRepository.GetAsync(input.TranscriptionId);
        var ids = input.DistributionIds?.Distinct().ToArray() ?? Array.Empty<Guid>();
        var recipientEmails = input.RecipientEmails?.Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToArray()
            ?? Array.Empty<string>();
        if (ids.Length == 0 && recipientEmails.Length == 0)
            throw new UserFriendlyException("Select at least one distribution recipient or enter an email address.");

        var queryable = await repository.GetQueryableAsync();
        var recipients = await AsyncExecuter.ToListAsync(queryable.Where(x => ids.Contains(x.Id)));

        foreach (var email in recipientEmails)
        {
            if (recipients.Any(x => string.Equals(x.Email, email, StringComparison.OrdinalIgnoreCase))) continue;
            recipients.Add(new TranscriptionDistribution(
                GuidGenerator.Create(), email, string.Empty, string.Empty, string.Empty, false));
        }

        await transcriptionMailService.ShareAsync(transcription, recipients);
    }

    [AllowAnonymous]
    public async Task SendRoundOffAsync()
    {
        var queryable = await repository.GetQueryableAsync();
        var recipients = await AsyncExecuter.ToListAsync(
            queryable.Where(x => x.ReceivesCompletionNotification));

        if (recipients.Count == 0)
            throw new UserFriendlyException("No distribution recipients have notifications enabled.");

        await transcriptionMailService.SendRoundOffAsync(recipients);
    }

    [AllowAnonymous]
    public Task<string> PreviewRoundOffAsync()
    {
        return transcriptionMailService.PreviewRoundOffTemplateAsync();
    }

    [AllowAnonymous]
    public async Task<string> PreviewShareAsync(PreviewShareTranscriptionDto input)
    {
        Check.NotNull(input, nameof(input));
        var transcription = await transcriptionRepository.GetAsync(input.TranscriptionId);
        return await transcriptionMailService.PreviewRoundOffAsync(transcription);
    }

    [AllowAnonymous]
    public async Task RoundOffAsync(RoundOffTranscriptionDto input)
    {
        Check.NotNull(input, nameof(input));
        var transcription = await transcriptionRepository.GetAsync(input.TranscriptionId);
        var ids = input.DistributionIds?.Distinct().ToArray() ?? Array.Empty<Guid>();
        var recipientEmails = input.RecipientEmails?.Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToArray()
            ?? Array.Empty<string>();

        if (ids.Length == 0 && recipientEmails.Length == 0)
            throw new UserFriendlyException("Select at least one distribution recipient or enter an email address.");

        var queryable = await repository.GetQueryableAsync();
        var recipients = await AsyncExecuter.ToListAsync(queryable.Where(x => ids.Contains(x.Id)));

        foreach (var email in recipientEmails)
        {
            if (recipients.Any(x => string.Equals(x.Email, email, StringComparison.OrdinalIgnoreCase))) continue;
            recipients.Add(new TranscriptionDistribution(
                GuidGenerator.Create(), email, string.Empty, string.Empty, string.Empty, false));
        }

        await transcriptionMailService.RoundOffAsync(transcription, recipients);
    }

    private static TranscriptionDistributionDto Map(TranscriptionDistribution entity) => new()
    {
        Id = entity.Id,
        Email = entity.Email,
        FirstName = entity.FirstName,
        Surname = entity.Surname,
        PhoneNumber = entity.PhoneNumber,
        ReceivesCompletionNotification = entity.ReceivesCompletionNotification
    };
}
