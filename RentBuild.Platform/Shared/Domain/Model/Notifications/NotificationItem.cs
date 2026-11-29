namespace RentBuild.Platform.Shared.Domain.Model.Notifications;

/// <summary>A private notification projected from a committed business fact.</summary>
/// <remarks>RentBuild — DataFlux integration.</remarks>
public sealed class NotificationItem
{
    public long Id
    {
        get; private set;
    }
    public string Source { get; private set; } = "";
    public int RecipientId
    {
        get; private set;
    }
    public int ReferenceId
    {
        get; private set;
    }
    public string Type { get; private set; } = "";
    public DateTimeOffset OccurredAt
    {
        get; private set;
    }
    public DateTimeOffset? ReadAt
    {
        get; private set;
    }
    public string EmailStatus { get; private set; } = "SKIPPED";
    private NotificationItem()
    {
    }
    public NotificationItem(string source, int recipientId, int referenceId, string type, DateTimeOffset at, bool emailEnabled)
    {
        if (recipientId <= 0 || referenceId <= 0)
            throw new ArgumentException("Invalid notification recipient or reference");
        Source = source;
        RecipientId = recipientId;
        ReferenceId = referenceId;
        Type = type;
        OccurredAt = at;
        EmailStatus = emailEnabled && source == "rentals" ? "PENDING" : "SKIPPED";
    }
    public void MarkRead() => ReadAt ??= DateTimeOffset.UtcNow;
    public void BeginEmail() => EmailStatus = "SENDING";
    public void FinishEmail(bool sent) => EmailStatus = sent ? "SENT" : "FAILED";
}
