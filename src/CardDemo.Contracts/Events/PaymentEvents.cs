namespace CardDemo.Contracts.Events;

[EventType("payment.billpaid")]
public sealed record PaymentBillPaid(
    long AcctId,
    decimal Amount,
    string TranId,
    DateTimeOffset PaidTs) : EventBase;
