using System.Security.Cryptography;
using UglyToad.PdfPig;

namespace RAG_LeavePolicy;

public sealed class DocumentService
{
    public string ExtractPdfText(string filePath)
    {
        if (!File.Exists(filePath)) throw new FileNotFoundException("PDF was not found.", filePath);
        if (!string.Equals(Path.GetExtension(filePath), ".pdf", StringComparison.OrdinalIgnoreCase))
            throw new NotSupportedException("Only PDF files are supported in Episode 3.");

        using var pdf = PdfDocument.Open(filePath);
        return string.Join(Environment.NewLine,
            pdf.GetPages().Select(p => p.Text).Where(x => !string.IsNullOrWhiteSpace(x)));
    }

    public IReadOnlyList<string> Chunk(string text, int chunkSize, int overlap)
    {
        if (string.IsNullOrWhiteSpace(text)) return Array.Empty<string>();
        if (chunkSize <= 0 || overlap < 0 || overlap >= chunkSize)
            throw new ArgumentException("ChunkSize must be > 0 and overlap must be smaller than ChunkSize.");

        var chunks = new List<string>();
        var start = 0;

        while (start < text.Length)
        {
            var length = Math.Min(chunkSize, text.Length - start);
            var chunk = text.Substring(start, length).Trim();
            if (!string.IsNullOrWhiteSpace(chunk)) chunks.Add(chunk);
            if (start + length >= text.Length) break;
            start += chunkSize - overlap;
        }
        return chunks;
    }

    public string ComputeSha256(string filePath)
    {
        using var stream = File.OpenRead(filePath);
        return Convert.ToHexString(SHA256.HashData(stream));
    }
}
