internal static partial class SqlHarnessEntryPoint
{
    // Readers must never observe an empty/partially written JSON witness. Publish
    // only after the original bytes are durable, with no overwrite of evidence.
    private static async Task PublishNativeWitnessAsync(string path, byte[] bytes)
    {
        if (bytes.Length is < 1 or > 65536) throw new InvalidOperationException("Native witness byte bound exceeded.");
        var pending = path + ".pending";
        await using (var stream = new FileStream(pending, new FileStreamOptions {
            Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None,
            Options = FileOptions.Asynchronous | FileOptions.WriteThrough }))
        {
            await stream.WriteAsync(bytes);
            await stream.FlushAsync();
            stream.Flush(flushToDisk: true);
        }
        File.Move(pending, path);
    }
}
