using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartComponents.LocalEmbeddings;
using SwiftMart.Services.SearchAPI.Data;
using SwiftMart.Services.SearchAPI.Models;

namespace SwiftMart.Services.SearchAPI.Controllers
{
    [Route("api/search")]
    [ApiController]
    public class SearchController : ControllerBase
    {
        private readonly SearchDbContext _db;
        private readonly LocalEmbedder _embedder;

        public SearchController(SearchDbContext db, LocalEmbedder embedder)
        {
            _db = db;
            _embedder = embedder;
        }

        [HttpGet]
        public async Task<IActionResult> Search([FromQuery] string query)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(query))
                {
                    return BadRequest("Search query cannot be empty.");
                }

                // Generate embedding for the search query
                var queryEmbedding = _embedder.Embed(query);

                // Fetch all products from search database
                var products = await _db.SearchProducts.ToListAsync();

                // Compute similarity and sort
                var results = products
                    .Select(p => new
                    {
                        Product = p,
                        Similarity = CosineSimilarity(queryEmbedding.Values.ToArray(), p.Embedding)
                    })
                    .OrderByDescending(x => x.Similarity)
                    .Select(x => x.Product)
                    .ToList();

                var response = new ResponseDto
                {
                    IsSuccess = true,
                    Result = results
                };

                return Ok(response);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new ResponseDto
                {
                    IsSuccess = false,
                    Message = ex.Message
                });
            }
        }

        [HttpPost]
        public async Task<IActionResult> UpsertProduct([FromBody] SearchProductDto dto)
        {
            try
            {
                var existing = await _db.SearchProducts.FindAsync(dto.ProductId);
                if (existing != null)
                {
                    existing.Name = dto.Name;
                    existing.Price = dto.Price;
                    existing.Description = dto.Description;
                    existing.CategoryName = dto.CategoryName;
                    existing.ImageUrl = dto.ImageUrl;
                    existing.Embedding = dto.Embedding.ToArray();
                    _db.SearchProducts.Update(existing);
                }
                else
                {
                    var searchProduct = new SearchProduct
                    {
                        ProductId = dto.ProductId,
                        Name = dto.Name,
                        Price = dto.Price,
                        Description = dto.Description,
                        CategoryName = dto.CategoryName,
                        ImageUrl = dto.ImageUrl,
                        Embedding = dto.Embedding.ToArray()
                    };
                    _db.SearchProducts.Add(searchProduct);
                }

                await _db.SaveChangesAsync();

                return Ok(new ResponseDto
                {
                    IsSuccess = true,
                    Message = "Product embedding upserted successfully."
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new ResponseDto
                {
                    IsSuccess = false,
                    Message = ex.Message
                });
            }
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> DeleteProduct(int id)
        {
            try
            {
                var existing = await _db.SearchProducts.FindAsync(id);
                if (existing != null)
                {
                    _db.SearchProducts.Remove(existing);
                    await _db.SaveChangesAsync();
                }

                return Ok(new ResponseDto
                {
                    IsSuccess = true,
                    Message = "Product removed from search index successfully."
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new ResponseDto
                {
                    IsSuccess = false,
                    Message = ex.Message
                });
            }
        }

        private static float CosineSimilarity(float[] vector1, float[] vector2)
        {
            if (vector1.Length != vector2.Length) return 0f;
            float dotProduct = 0f;
            float normA = 0f;
            float normB = 0f;
            for (int i = 0; i < vector1.Length; i++)
            {
                dotProduct += vector1[i] * vector2[i];
                normA += vector1[i] * vector1[i];
                normB += vector2[i] * vector2[i];
            }
            if (normA == 0f || normB == 0f) return 0f;
            return dotProduct / (MathF.Sqrt(normA) * MathF.Sqrt(normB));
        }
    }

    public class SearchProductDto
    {
        public int ProductId { get; set; }
        public string Name { get; set; }
        public double Price { get; set; }
        public string Description { get; set; }
        public string CategoryName { get; set; }
        public string? ImageUrl { get; set; }
        public List<float> Embedding { get; set; }
    }

    public class ResponseDto
    {
        public object? Result { get; set; }
        public bool IsSuccess { get; set; } = true;
        public string Message { get; set; } = "";
    }
}
