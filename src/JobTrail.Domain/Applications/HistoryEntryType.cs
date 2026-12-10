namespace JobTrail.Domain.Applications;

public enum HistoryEntryType
{
    Application = 0,
    Mail = 1,
    Call = 2,
    Interview = 3,
    Offer = 4,
    Rejection = 5,
    Note = 6,
    Other = 7,
}

public enum HistoryDirection
{
    Incoming = 0,
    Outgoing = 1,

    /// <summary>Own note or preparation, not a contact with the company.</summary>
    Internal = 2,
}
