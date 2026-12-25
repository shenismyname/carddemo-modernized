using CardDemo.Account.Api.Data;
using CardDemo.Payment.Api.Data;
using CardDemo.Transaction.Api.Data;

namespace CardDemo.Seed;

public static class SequenceSyncSql
{
    public static readonly string CustomersSequence =
        $"SELECT setval('{AccountDbContext.CustomerIdSequenceName}', GREATEST(COALESCE((SELECT MAX(cust_id) FROM customers), 1), (SELECT last_value FROM {AccountDbContext.CustomerIdSequenceName})), ((SELECT COUNT(*) > 0 FROM customers) OR (SELECT is_called FROM {AccountDbContext.CustomerIdSequenceName})));";

    public static readonly string AccountsSequence =
        $"SELECT setval('{AccountDbContext.AccountIdSequenceName}', GREATEST(COALESCE((SELECT MAX(acct_id) FROM accounts), 1), (SELECT last_value FROM {AccountDbContext.AccountIdSequenceName})), ((SELECT COUNT(*) > 0 FROM accounts) OR (SELECT is_called FROM {AccountDbContext.AccountIdSequenceName})));";

    public static readonly string TransactionsSequence =
        $"SELECT setval('{TransactionDbContext.TransactionIdSequenceName}', GREATEST(COALESCE((SELECT MAX(CAST(tran_id AS bigint)) FROM transactions WHERE tran_id ~ '^[0-9]+$'), 1), (SELECT last_value FROM {TransactionDbContext.TransactionIdSequenceName})), ((SELECT EXISTS (SELECT 1 FROM transactions WHERE tran_id ~ '^[0-9]+$')) OR (SELECT is_called FROM {TransactionDbContext.TransactionIdSequenceName})));";

    public static readonly string PaymentsSequence =
        $"SELECT setval('{PaymentDbContext.PaymentTranIdSequenceName}', GREATEST(COALESCE((SELECT MAX(CAST(SUBSTRING(tran_id FROM 4) AS bigint)) FROM payments WHERE tran_id ~ '^PAY[0-9]+$'), 1), (SELECT last_value FROM {PaymentDbContext.PaymentTranIdSequenceName})), ((SELECT EXISTS (SELECT 1 FROM payments WHERE tran_id ~ '^PAY[0-9]+$')) OR (SELECT is_called FROM {PaymentDbContext.PaymentTranIdSequenceName})));";
}
