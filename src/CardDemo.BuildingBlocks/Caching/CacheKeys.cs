namespace CardDemo.BuildingBlocks.Caching;

public static class CacheKeys
{
    public static string TranType(string typeCd) => $"trantype:{typeCd}";
    public static string TranCat(string typeCd, int catCd) => $"trancat:{typeCd}:{catCd}";
    public static string Account(long acctId) => $"acct:{acctId}";
    public static string Card(string cardNum) => $"card:{cardNum}";
    public static string Xref(string cardNum) => $"xref:{cardNum}";
    public static string Menu(string role) => $"menu:{role}";
    public static string RevokedUser(string userId) => $"auth:revoked:{userId.Trim().ToUpperInvariant()}";
}
