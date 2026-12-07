using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace ResourceryPlatformWorkflow.Workflow.Transcriptions;

public class TranscriptionDistribution : FullAuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public string Email { get; private set; } = string.Empty;
    public string FirstName { get; private set; } = string.Empty;
    public string Surname { get; private set; } = string.Empty;
    public string PhoneNumber { get; private set; } = string.Empty;
    public bool ReceivesCompletionNotification { get; private set; }

    protected TranscriptionDistribution() { }

    public TranscriptionDistribution(Guid id, string email, string firstName, string surname, string phoneNumber, bool receivesCompletionNotification)
        : base(id)
    {
        SetEmail(email);
        SetFirstName(firstName);
        SetSurname(surname);
        SetPhoneNumber(phoneNumber);
        ReceivesCompletionNotification = receivesCompletionNotification;
    }

    public void SetEmail(string email)
    {
        Email = Check.NotNullOrWhiteSpace(email, nameof(email)).Trim();
    }

    public void SetFirstName(string firstName)
    {
        FirstName = string.IsNullOrWhiteSpace(firstName) ? string.Empty : firstName.Trim();
    }

    public void SetSurname(string surname)
    {
        Surname = string.IsNullOrWhiteSpace(surname) ? string.Empty : surname.Trim();
    }

    public void SetPhoneNumber(string phoneNumber)
    {
        PhoneNumber = string.IsNullOrWhiteSpace(phoneNumber) ? string.Empty : phoneNumber.Trim();
    }

    public void SetReceivesCompletionNotification(bool receivesCompletionNotification)
    {
        ReceivesCompletionNotification = receivesCompletionNotification;
    }
}
