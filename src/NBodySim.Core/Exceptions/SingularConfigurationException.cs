namespace NBodySim.Core.Exceptions;

/// <summary>
/// Ngoại lệ khi hai thiên thể trùng vị trí (r = 0) mà không có tham số làm mềm (ε_soft = 0), gây chia cho 0.
/// </summary>
public sealed class SingularConfigurationException : NBodySimulationException
{
    public SingularConfigurationException(string message)
        : base("ERR_SINGULAR_CONFIGURATION", message)
    {
    }
}
