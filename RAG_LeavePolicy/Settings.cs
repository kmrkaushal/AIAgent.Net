
public class Settings{
    public AzureOpenAI AzureOpenAI { get; set; } = new AzureOpenAI();
    public Postgres Postgres { get; set; } = new Postgres();
    public Rag Rag { get; set; } = new Rag();
}
public class AzureOpenAI
{
    public string LLM { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;
    public string Deployment { get; set; } = string.Empty;
    public string Embedding { get; set; } = string.Empty;
}
public class Postgres
{
    public string ConnectionString { get; set; } = string.Empty;
}
public class Rag
{
    public int? ChunkSize { get; set; }
    public int? ChunkOverlap { get; set; }
    public int? TopK { get; set; }
}