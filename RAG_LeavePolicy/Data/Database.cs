using Npgsql;

namespace RAG_LeavePolicy;

public sealed class Database
{
    private readonly string _connectionString;
    public Database(string connectionString) => _connectionString = connectionString;
    public NpgsqlConnection CreateConnection() => new(_connectionString);

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE EXTENSION IF NOT EXISTS vector;

            CREATE TABLE IF NOT EXISTS documents (
                id UUID PRIMARY KEY,
                file_name TEXT NOT NULL,
                content_hash TEXT NOT NULL UNIQUE,
                uploaded_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
            );

            CREATE TABLE IF NOT EXISTS document_chunks (
                id UUID PRIMARY KEY,
                document_id UUID NOT NULL REFERENCES documents(id) ON DELETE CASCADE,
                chunk_number INTEGER NOT NULL,
                content TEXT NOT NULL,
                embedding vector(1536) NOT NULL,
                metadata JSONB NOT NULL DEFAULT '{}'::jsonb,
                UNIQUE(document_id, chunk_number)
            );

            CREATE INDEX IF NOT EXISTS ix_document_chunks_document_id
                ON document_chunks(document_id);

            CREATE INDEX IF NOT EXISTS ix_document_chunks_embedding
                ON document_chunks USING hnsw (embedding vector_cosine_ops);
            """;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}