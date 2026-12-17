namespace NBodySim.Core.Exceptions;

/// <summary>
/// Ngoại lệ khi phát hiện trạng thái số học bất ổn định (NaN hoặc Infinity) trong quá trình tích phân.
/// </summary>
public sealed class NumericalInstabilityException : NBodySimulationException
{
    public NumericalInstabilityException(string message)
        : base("ERR_NUMERICAL_INSTABILITY", message)
    {
    }
}
