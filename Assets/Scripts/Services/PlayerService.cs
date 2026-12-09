public sealed class PlayerService : IPlayerService
{
    private readonly EventBus _events;
    private Player _current;

    public PlayerService(EventBus events)
    {
        _events = events;
    }

    public Player Current => _current;

    public void Register(Player player)
    {
        if (player == null) return;
        if (ReferenceEquals(_current, player)) return;

        _current = player;
        _events.Publish(new PlayerSpawned(player));
    }

    public void Unregister(Player player)
    {
        if ((object)_current == null || !ReferenceEquals(_current, player)) return;

        Player previous = _current;
        _current = null;
        _events.Publish(new PlayerDespawned(previous));
    }
}
