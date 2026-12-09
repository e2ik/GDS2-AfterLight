public sealed class CameraService : ICameraService
{
    private readonly EventBus _events;
    private CameraFollow2D _current;

    public CameraService(EventBus events)
    {
        _events = events;
    }

    public CameraFollow2D Current => _current;

    public void Register(CameraFollow2D camera)
    {
        if (camera == null) return;
        if (ReferenceEquals(_current, camera)) return;

        _current = camera;
        _events.Publish(new CameraRegistered(camera));
    }

    public void Unregister(CameraFollow2D camera)
    {
        if ((object)_current == null || !ReferenceEquals(_current, camera)) return;

        CameraFollow2D previous = _current;
        _current = null;
        _events.Publish(new CameraUnregistered(previous));
    }
}
