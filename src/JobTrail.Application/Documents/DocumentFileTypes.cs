using JobTrail.Application.Common;

namespace JobTrail.Application.Documents;

/// <summary>Which files can be uploaded: PDF, Word (DOCX), PNG and JPEG, at most <see cref="MaxSize"/> bytes.</summary>
public static class DocumentFileTypes
{
    public const long MaxSize = 20 * 1024 * 1024;

    public const string InvalidFileCode = "invalid_file";

    private static readonly Dictionary<string, (string ContentType, byte[] Signature)> Types = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = ("application/pdf", "%PDF"u8.ToArray()),
        [".docx"] = ("application/vnd.openxmlformats-officedocument.wordprocessingml.document", [0x50, 0x4B, 0x03, 0x04]),
        [".png"] = ("image/png", [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]),
        [".jpg"] = ("image/jpeg", [0xFF, 0xD8, 0xFF]),
        [".jpeg"] = ("image/jpeg", [0xFF, 0xD8, 0xFF]),
    };

    /// <summary>Longest signature, i.e. how many leading bytes <see cref="Check"/> needs.</summary>
    public static int SignatureLength { get; } = Types.Values.Max(t => t.Signature.Length);

    /// <summary>
    /// Checks extension, size and the leading bytes of the content (so a renamed file is caught) and returns the
    /// content type. Throws <see cref="UnprocessableException"/> with <see cref="InvalidFileCode"/>.
    /// </summary>
    public static string Check(string fileName, long size, ReadOnlySpan<byte> header)
    {
        var extension = Path.GetExtension(fileName);
        if (!Types.TryGetValue(extension, out var type))
        {
            throw new UnprocessableException(InvalidFileCode, "Only PDF, DOCX, PNG and JPG files are allowed.");
        }

        if (size <= 0)
        {
            throw new UnprocessableException(InvalidFileCode, "The file is empty.");
        }

        if (size > MaxSize)
        {
            throw new UnprocessableException(InvalidFileCode, $"The file must be at most {MaxSize / 1024 / 1024} MB.");
        }

        return header.StartsWith(type.Signature)
            ? type.ContentType
            : throw new UnprocessableException(InvalidFileCode, $"The content is not a {extension.TrimStart('.').ToUpperInvariant()} file.");
    }
}
