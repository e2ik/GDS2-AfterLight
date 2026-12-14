public sealed class NullCharacterStats : ICharacterStats
{
    public static readonly NullCharacterStats Instance = new NullCharacterStats();
    private NullCharacterStats() { }
    public PlayerStats Stats => null;
}