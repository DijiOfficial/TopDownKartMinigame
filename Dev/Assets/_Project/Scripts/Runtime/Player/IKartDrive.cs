namespace Battlekart
{
    public interface IKartDrive
    {
        ICarInputSource ActiveInputSource { get; }
        float TopSpeedKmh { get; }
        float ReverseTopSpeedKmh { get; }
    }
}
