namespace TanaHub.Bridge;

public static class BridgeProtocol
{
    /// <summary>One JSON response line, optionally followed by exactly binaryLength page bytes.</summary>
    public static async Task RunAsync(
        BridgeHandler handler,
        TextReader input,
        TextWriter output,
        CancellationToken cancellationToken = default,
        Stream? binaryOutput = null)
    {
        while (await input.ReadLineAsync(cancellationToken) is { } line)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            byte[]? page = null;
            var response = await handler.HandleAsync(line, cancellationToken,
                binaryOutput == null ? null : bytes => page = bytes);
            await output.WriteLineAsync(response.AsMemory(), cancellationToken);
            await output.FlushAsync(cancellationToken);
            if (page != null && binaryOutput != null)
            {
                await binaryOutput.WriteAsync(page, cancellationToken);
                await binaryOutput.FlushAsync(cancellationToken);
            }
        }
    }
}
