using Npgsql;
using System.Globalization;

namespace RAG_LeavePolicy;

public sealed class VectorStoreService
{
    private readonly string _connectionString;
    public VectorStoreService(string connectionString) => _connectionString = connectionString;

    public async Task<Guid?> FindDocumentByHashAsync(string hash, CancellationToken ct = default)
    {
        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT id FROM documents WHERE content_hash = @hash LIMIT 1";
        command.Parameters.AddWithValue("hash", hash);
        var result = await command.ExecuteScalarAsync(ct);
        return result is Guid id ? id : null;
    }

    public async Task<Guid> InsertDocumentAsync(string fileName, string hash, CancellationToken ct = default)
    {
        var existing = await FindDocumentByHashAsync(hash, ct);
        if (existing.HasValue) return existing.Value;

        var id = Guid.NewGuid();
        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO documents (id, file_name, content_hash)
            VALUES (@id, @fileName, @hash);
            """;
        command.Parameters.AddWithValue("id", id);
        command.Parameters.AddWithValue("fileName", fileName);
        command.Parameters.AddWithValue("hash", hash);
        await command.ExecuteNonQueryAsync(ct);
        return id;
    }

    public async Task InsertChunkAsync(Guid documentId, int chunkNumber, string content,
        ReadOnlyMemory<float> embedding, CancellationToken ct = default)
    {
        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO document_chunks
                (id, document_id, chunk_number, content, embedding)
            VALUES
                (@id, @documentId, @chunkNumber, @content, @embedding::vector);
            """;
        command.Parameters.AddWithValue("id", Guid.NewGuid());
        command.Parameters.AddWithValue("documentId", documentId);
        command.Parameters.AddWithValue("chunkNumber", chunkNumber);
        command.Parameters.AddWithValue("content", content);
        command.Parameters.AddWithValue("embedding", ToVectorLiteral(embedding.Span));
        await command.ExecuteNonQueryAsync(ct);
    }

    public async Task<IReadOnlyList<(string FileName, int ChunkNumber, string Content)>> SearchAsync(
        ReadOnlyMemory<float> queryEmbedding, int topK, CancellationToken ct = default)
    {
        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT d.file_name, c.chunk_number, c.content
            FROM document_chunks c
            INNER JOIN documents d ON d.id = c.document_id
            ORDER BY c.embedding <=> @embedding::vector
            LIMIT @topK;
            """;
        command.Parameters.AddWithValue("embedding", ToVectorLiteral(queryEmbedding.Span));
        command.Parameters.AddWithValue("topK", topK);

        var results = new List<(string, int, string)>();
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            results.Add((reader.GetString(0), reader.GetInt32(1), reader.GetString(2)));
        return results;
    }

    private static string ToVectorLiteral(ReadOnlySpan<float> vector) =>
        "[" + string.Join(",", vector.ToArray().Select(x => x.ToString(CultureInfo.InvariantCulture))) + "]";
}