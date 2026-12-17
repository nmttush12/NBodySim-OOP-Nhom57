namespace NBodySim.Core.Exceptions;

/// <summary>
/// Ngoại lệ khi tham số đầu vào hoặc tệp cấu hình nằm ngoài miền hợp lệ (Δt ≤ 0, m ≤ 0, θ &lt; 0...).
/// </summary>
public sealed class OutOfDomainParameterException : NBodySimulationException
{
    public string ParameterName { get; }

    public OutOfDomainParameterException(string parameterName, string message, Exception? innerException = null)
        : base("ERR_OUT_OF_DOMAIN", message, innerException)
    {
        ParameterName = parameterName;
    }
}
