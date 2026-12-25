using CardDemo.Account.Api.Data;
using CardDemo.Payment.Api.Data;
using CardDemo.Transaction.Api.Data;

namespace CardDemo.Seed;

public static class SequenceSyncSql
{
    public static readonly string CustomersSequence =
        $"SELECT setval('{AccountDbContext.CustomerIdSequenceName}', COALESCE((SELECT MAX(cust_id) FROM customers), 1), (SELECT COUNT(*) > 0 FROM customers));";

    public static readonly string AccountsSequence =
        $"SELECT setval('{AccountDbContext.AccountIdSequenceName}', COALESCE((SELECT MAX(acct_id) FROM accounts), 1), (SELECT COUNT(*) > 0 FROM accounts));";

    public static readonly string TransactionsSequence =
        $"SELECT setval('{TransactionDbContext.TransactionIdSequenceName}', COALESCE((SELECT MAX(CAST(tran_id AS bigint)) FROM transactions WHERE tran_id ~ '^[0-9]+$'), 1), (SELECT EXISTS (SELECT 1 FROM transactions WHERE tran_id ~ '^[0-9]+$')));";

    public static readonly string PaymentsSequence =
        $"SELECT setval('{PaymentDbContext.PaymentTranIdSequenceName}', COALESCE((SELECT MAX(CAST(SUBSTRING(tran_id FROM 4) AS bigint)) FROM payments WHERE tran_id ~ '^PAY[0-9]+$'), 1), (SELECT EXISTS (SELECT 1 FROM payments WHERE tran_id ~ '^PAY[0-9]+$')));";
}
