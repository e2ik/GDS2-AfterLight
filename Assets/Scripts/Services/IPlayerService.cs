public interface IPlayerService
{
    Player Current { get; }
    void Register(Player player);
    void Unregister(Player player);
}
