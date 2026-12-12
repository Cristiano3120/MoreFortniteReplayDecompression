using MoreFortniteReplayDecompression.StronglyTypedIds;

namespace MoreFortniteReplayDecompression.Reading;

/// <summary>
/// Storm surge: in tournaments the teams with the least damage dealt lose health every few seconds in the late game. The replay
/// has no surge event. Every surge tick is a gameplay effect <c>GET_DirectEnvironmentDamage</c> on the victim's pawn (health part,
/// also sent with 0 when only the shield was hit) plus a <c>GameplayCue.Damage.Shielded</c> cue without instigator for the
/// shield part, both in the same frame (checked on a server replay of a trios tournament: ticks every ~5 s, 25 damage each).
/// </summary>
public sealed partial class FullExportReader
{
    /// <summary>Gameplay effect of a surge tick.</summary>
    private const string SurgeDamageEffect = "GET_DirectEnvironmentDamage";

    /// <summary>The shield part of a surge tick arrives in the same frame as the health part, at most this many seconds before it.</summary>
    private const float SurgeShieldSeconds = 0.1f;

    // Last shield damage without an instigator per pawn: the shield part of a surge tick that is still to come.
    private readonly Dictionary<ChannelGuid, (float T, float Amount)> _pawnUnattributedShield = new();
    private readonly List<(float T, ChannelGuid Pawn, float Health, float Shield)> _pendingSurges = [];

    private void TrackUnattributedShieldDamage(ChannelIndex victimPawnChannel, float amount)
    {
        if (amount > 0 && _channelGuid.TryGetValue(victimPawnChannel, out ChannelGuid victim))
        {
            _pawnUnattributedShield[victim] = (CurrentTimeSeconds, amount);
        }
    }

    private void TrackSurge(ChannelIndex victimPawnChannel, float health)
    {
        if (!_channelGuid.TryGetValue(victimPawnChannel, out ChannelGuid victim))
        {
            return;
        }

        float shield = 0;
        if (_pawnUnattributedShield.Remove(victim, out (float T, float Amount) part) && CurrentTimeSeconds - part.T <= SurgeShieldSeconds)
        {
            shield = part.Amount;
        }

        if (health > 0 || shield > 0)
        {
            _pendingSurges.Add((CurrentTimeSeconds, victim, health, shield));
        }
    }
}
