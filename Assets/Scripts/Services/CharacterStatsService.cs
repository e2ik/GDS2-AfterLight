using System;

public sealed class CharacterStatsService : ICharacterStats
{
    private readonly PlayerStats _stats;
    public CharacterStatsService(PlayerStats stats) { _stats = stats; }
    public PlayerStats Stats => _stats;
}