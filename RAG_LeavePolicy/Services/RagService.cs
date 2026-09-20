using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.Embeddings;

namespace RAG_LeavePolicy;

public sealed class RagService
{
    private readonly Kernel _kernel;
    private readonly ITextEmbeddingGenerationService _embeddings;
    private readonly VectorStoreService _store;
    private readonly int _topK;

    public RagService(Kernel kernel, ITextEmbeddingGenerationService embeddings,
        VectorStoreService store, int topK)
    {
        _kernel = kernel; _embeddings = embeddings; _store = store; _topK = topK;
    }

    public async Task<string> AskAsync(string question, CancellationToken ct = default)
    {
        var queryEmbedding = await _embeddings.GenerateEmbeddingAsync(question, cancellationToken: ct);
        var matches = await _store.SearchAsync(queryEmbedding, _topK, ct);

        if (matches.Count == 0) return "I couldn't find relevant information in the knowledge base.";

        var context = string.Join("\n\n---\n\n",
            matches.Select(x => $"[Source: {x.FileName}, Chunk: {x.ChunkNumber}]\n{x.Content}"));

        var prompt = """
            You are a company knowledge assistant.

            Use ONLY the supplied context to answer the question.
            Do not invent facts.
            If the answer is not in the context, say:
            "I don't have enough information in the provided documents."

            Keep the answer concise and include the source document/chunk.

            CONTEXT:
            {{$context}}

            QUESTION:
            {{$question}}
            """;

        var function = _kernel.CreateFunctionFromPrompt(prompt);
        var result = await _kernel.InvokeAsync(function,
            new KernelArguments { ["context"] = context, ["question"] = question }, ct);
        return result.ToString();
    }
}