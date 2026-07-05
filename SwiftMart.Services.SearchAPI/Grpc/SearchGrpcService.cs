using Grpc.Core;
using SmartComponents.LocalEmbeddings;
using SwiftMart.Services.SearchAPI.Grpc;

namespace SwiftMart.Services.SearchAPI.GrpcServices
{
    public class SearchGrpcService : SearchGrpc.SearchGrpcBase
    {
        private readonly LocalEmbedder _embedder;

        public SearchGrpcService(LocalEmbedder embedder)
        {
            _embedder = embedder;
        }

        public override Task<GetEmbeddingResponse> GetEmbedding(GetEmbeddingRequest request, ServerCallContext context)
        {
            try
            {
                var embedding = _embedder.Embed(request.Text);
                var response = new GetEmbeddingResponse();
                response.Embedding.AddRange(embedding.Values.ToArray());
                return Task.FromResult(response);
            }
            catch (Exception ex)
            {
                throw new RpcException(new Status(StatusCode.Internal, ex.Message));
            }
        }
    }
}
