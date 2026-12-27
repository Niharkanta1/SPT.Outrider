namespace Outrider.Core;

public enum RaidRole
{
    Unknown,
    Solo,
    Host,
    Headless,
    Client,
}

public static class RaidRoleRules
{
    /// <summary>
    /// Decides which role this machine has. A null flag means Fika is loaded but the value could not be
    /// read; the result is then Unknown, which keeps the AI idle.
    /// </summary>
    public static RaidRole Resolve(bool fikaLoaded, bool? isClient, bool? isServer, bool? isHeadless)
    {
        if (!fikaLoaded)
        {
            return RaidRole.Solo;
        }

        if (isClient is null || isServer is null || isHeadless is null)
        {
            return RaidRole.Unknown;
        }

        if (isHeadless.Value)
        {
            return RaidRole.Headless;
        }

        if (isClient.Value)
        {
            return RaidRole.Client;
        }

        return isServer.Value ? RaidRole.Host : RaidRole.Solo;
    }

    public static bool RunsAi(this RaidRole role) =>
        role is RaidRole.Solo or RaidRole.Host or RaidRole.Headless;
}
