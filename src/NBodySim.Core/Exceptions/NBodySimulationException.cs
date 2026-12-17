namespace NBodySim.Core.Exceptions;

/// <summary>
/// Lớp ngoại lệ cơ sở trừu tượng cho toàn bộ hệ thống mô phỏng N-vật thể.
/// </summary>
public abstract class NBodySimulationException : Exception
{
    public string ErrorCode { get; }

    protected NBodySimulationException(string errorCode, string message, Exception? innerException = null)
        : base(message, innerException)
    {
        ErrorCode = errorCode;
    }
}
