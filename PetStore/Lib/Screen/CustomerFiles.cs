using Grpc.Core;
using StillDeep.Intelligence.Contracts.V1;
using Timestamp = Google.Protobuf.WellKnownTypes.Timestamp;

namespace StillDeep.Examples.PetStore.Screen;

/// <summary>
/// Files of a customer's record through the contract (<c>CustomerFileService</c>): a file's whole content, read in chunks,
/// and the limits the post shares with the server (<c>CustomerFileLimits</c>) to refuse early what the server would refuse.
/// Unknown limits (list not read yet): nothing is refused here, the server decides.
/// </summary>
public static class CustomerFiles
{
    /// <summary>The file's format is accepted at the post (extension among <c>accepted_extensions</c>).</summary>
    public static bool Accepts(CustomerFileLimits? limits, string fileName)
    {
        if (limits is not { AcceptedExtensions.Count: > 0 })
        {
            return true;
        }
        string extension = Path.GetExtension(fileName ?? string.Empty);
        return extension.Length > 0 && limits.AcceptedExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>The file exceeds what a post may add (<c>max_upload_bytes</c>).</summary>
    public static bool TooLarge(CustomerFileLimits? limits, long bytes)
        => limits is { MaxUploadBytes: > 0 } && bytes > limits.MaxUploadBytes;

    /// <summary>
    /// A file's whole content (<c>ReadFile</c>, chunks in order), its original name and its type, given with the first chunk.
    /// </summary>
    public static async Task<CustomerFileContent> ReadAsync(PostScreen screen, string fileId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(screen);
        using AsyncServerStreamingCall<CustomerFileChunk> call = screen.Client.CustomerFile.ReadFile(new CustomerFileRequest { FileId = fileId }, cancellationToken: ct);
        using MemoryStream content = new();
        string fileName = string.Empty;
        string contentType = string.Empty;
        while (await call.ResponseStream.MoveNext(ct).ConfigureAwait(false))
        {
            CustomerFileChunk chunk = call.ResponseStream.Current;
            if (fileName.Length == 0 && chunk.FileName.Length > 0)
            {
                fileName = chunk.FileName;
            }
            if (contentType.Length == 0 && chunk.ContentType.Length > 0)
            {
                contentType = chunk.ContentType;
            }
            chunk.Content.WriteTo(content);
        }
        return new CustomerFileContent(fileName, content.ToArray(), contentType);
    }

    /// <summary>Day of a record document, kept at midnight UTC: its day, without time zone; null without a date.</summary>
    public static DateOnly? DayOf(Timestamp? date) => date is null ? null : DateOnly.FromDateTime(date.ToDateTime());

    /// <summary>A typed day, at midnight UTC as the contract keeps a document's date.</summary>
    public static Timestamp DateOf(DateOnly day) => Timestamp.FromDateTime(day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
}

/// <summary>Content of a record file, its original name (with its extension) and its type (empty when not given).</summary>
public sealed record CustomerFileContent(string FileName, ReadOnlyMemory<byte> Content, string ContentType);
