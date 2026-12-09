public interface ICameraService
{
    CameraFollow2D Current { get; }
    void Register(CameraFollow2D camera);
    void Unregister(CameraFollow2D camera);
}
