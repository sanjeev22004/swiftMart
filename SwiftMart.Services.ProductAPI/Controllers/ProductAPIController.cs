using AutoMapper;
using SwiftMart.Services.ProductAPI.Data;
using SwiftMart.Services.ProductAPI.Models;
using SwiftMart.Services.ProductAPI.Models.Dto;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SwiftMart.Services.SearchAPI.Grpc;
using System.Net.Http.Json;

namespace SwiftMart.Services.ProductAPI.Controllers
{
    [Route("api/product")]
    [ApiController]
    public class ProductAPIController : ControllerBase
    {
        private readonly AppDbContext _db;
        private readonly IMapper _mapper;
        private readonly SearchGrpc.SearchGrpcClient _searchGrpcClient;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IConfiguration _configuration;
        private ResponseDto _response;

        public ProductAPIController(
            AppDbContext db, 
            IMapper mapper, 
            SearchGrpc.SearchGrpcClient searchGrpcClient,
            IHttpClientFactory httpClientFactory,
            IConfiguration configuration)
        {
            _db = db;
            _mapper = mapper;
            _searchGrpcClient = searchGrpcClient;
            _httpClientFactory = httpClientFactory;
            _configuration = configuration;
            _response = new ResponseDto();
        }

        [HttpGet]
        public ResponseDto Get()
        {
            try
            {
                IEnumerable<Product> objList = _db.Products.OrderBy(p => p.ProductId).ToList();
                _response.Result = _mapper.Map<IEnumerable<ProductDto>>(objList);
            }
            catch (Exception ex)
            {
                _response.IsSuccess = false;
                _response.Message = ex.Message;
            }
            return _response;
        }

        [HttpGet]
        [Route("{id:int}")]
        public ResponseDto Get(int id)
        {
            try
            {
                Product obj = _db.Products.First(u=>u.ProductId==id);
                _response.Result = _mapper.Map<ProductDto>(obj);
            }
            catch (Exception ex)
            {
                _response.IsSuccess = false;
                _response.Message = ex.Message;
            }
            return _response;
        }

       [HttpPost]
        [Authorize(Roles = "ADMIN")]
        public async Task<ResponseDto> Post(ProductDto ProductDto)
        {
            try
            {
                Product product = _mapper.Map<Product>(ProductDto);
                _db.Products.Add(product);
                await _db.SaveChangesAsync();

                if (ProductDto.Image != null)
                {
                    string fileName = product.ProductId + Path.GetExtension(ProductDto.Image.FileName);
                    string filePath = Path.Combine("wwwroot", "ProductImages", fileName);

                    //I have added the if condition to remove the any image with same name if that exist in the folder by any change
                        var directoryLocation = Path.Combine(Directory.GetCurrentDirectory(), filePath);
                        FileInfo file = new FileInfo(directoryLocation);
                        if (file.Exists)
                        {
                            file.Delete();
                        }

                    var filePathDirectory = Path.Combine(Directory.GetCurrentDirectory(), filePath);
                    using (var fileStream = new FileStream(filePathDirectory, FileMode.Create))
                    {
                        ProductDto.Image.CopyTo(fileStream);
                    }
                    var baseUrl = _configuration["ProductImageBaseUrl"] ?? $"{Request.Scheme}://{Request.Host}{Request.PathBase}";
                    product.ImageUrl = baseUrl+ "/ProductImages/"+ fileName;
                    product.ImageLocalPath = filePath;
                }
                else
                {
                    product.ImageUrl = "https://placehold.co/600x400";
                }
                _db.Products.Update(product);
                await _db.SaveChangesAsync();

                // Synchronize to Search index via REST, fetching embedding via gRPC
                await SyncSearchEmbedding(product);

                _response.Result = _mapper.Map<ProductDto>(product);
            }
            catch (Exception ex)
            {
                _response.IsSuccess = false;
                _response.Message = ex.Message;
            }
            return _response;
        }


        [HttpPut]
        [Authorize(Roles = "ADMIN")]
        public async Task<ResponseDto> Put(ProductDto ProductDto)
        {
            try
            {
                Product product = _mapper.Map<Product>(ProductDto);

                if (ProductDto.Image != null)
                {
                    if (!string.IsNullOrEmpty(product.ImageLocalPath))
                    {
                        var oldFilePathDirectory = Path.Combine(Directory.GetCurrentDirectory(), product.ImageLocalPath);
                        FileInfo file = new FileInfo(oldFilePathDirectory);
                        if (file.Exists)
                        {
                            file.Delete();
                        }
                    }

                    string fileName = product.ProductId + Path.GetExtension(ProductDto.Image.FileName);
                    string filePath = Path.Combine("wwwroot", "ProductImages", fileName);
                    var filePathDirectory = Path.Combine(Directory.GetCurrentDirectory(), filePath);
                    using (var fileStream = new FileStream(filePathDirectory, FileMode.Create))
                    {
                        ProductDto.Image.CopyTo(fileStream);
                    }
                    var baseUrl = _configuration["ProductImageBaseUrl"] ?? $"{Request.Scheme}://{Request.Host}{Request.PathBase}";
                    product.ImageUrl = baseUrl + "/ProductImages/" + fileName;
                    product.ImageLocalPath = filePath;
                }

                _db.Products.Update(product);
                await _db.SaveChangesAsync();

                // Synchronize to Search index via REST, fetching embedding via gRPC
                await SyncSearchEmbedding(product);

                _response.Result = _mapper.Map<ProductDto>(product);
            }
            catch (Exception ex)
            {
                _response.IsSuccess = false;
                _response.Message = ex.Message;
            }
            return _response;
        }

        [HttpDelete]
        [Route("{id:int}")]
        [Authorize(Roles = "ADMIN")]
        public async Task<ResponseDto> Delete(int id)
        {
            try
            {
                Product obj = _db.Products.First(u=>u.ProductId==id);
                if (!string.IsNullOrEmpty(obj.ImageLocalPath))
                {
                    var oldFilePathDirectory = Path.Combine(Directory.GetCurrentDirectory(), obj.ImageLocalPath);
                    FileInfo file = new FileInfo(oldFilePathDirectory);
                    if (file.Exists)
                    {
                        file.Delete();
                    }
                }
                _db.Products.Remove(obj);
                await _db.SaveChangesAsync();

                // Remove from Search index via REST
                try
                {
                    var searchApiBaseUrl = _configuration["ServiceUrls:SearchAPI"] ?? "https://localhost:7005";
                    var handler = new HttpClientHandler
                    {
                        ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
                    };
                    using var customClient = new HttpClient(handler);
                    var response = await customClient.DeleteAsync($"{searchApiBaseUrl}/api/search/{id}");
                    if (!response.IsSuccessStatusCode)
                    {
                        var errorContent = await response.Content.ReadAsStringAsync();
                        Console.WriteLine($"Failed to delete product from search index. Status: {response.StatusCode}, Error: {errorContent}");
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Failed to delete product {id} from search index: {ex.Message}");
                }
            }
            catch (Exception ex)
            {
                _response.IsSuccess = false;
                _response.Message = ex.Message;
            }
            return _response;
        }

        private async Task SyncSearchEmbedding(Product product)
        {
            try
            {
                var textToEmbed = $"Name: {product.Name}. Description: {product.Description}. Category: {product.CategoryName}.";
                var embeddingResponse = await _searchGrpcClient.GetEmbeddingAsync(new GetEmbeddingRequest { Text = textToEmbed });

                var searchProductDto = new
                {
                    ProductId = product.ProductId,
                    Name = product.Name,
                    Price = product.Price,
                    Description = product.Description ?? "",
                    CategoryName = product.CategoryName ?? "",
                    ImageUrl = product.ImageUrl ?? "",
                    Embedding = embeddingResponse.Embedding.ToList()
                };

                var searchApiBaseUrl = _configuration["ServiceUrls:SearchAPI"] ?? "https://localhost:7005";
                var client = _httpClientFactory.CreateClient();

                // Bypass SSL check for local dev
                var handler = new HttpClientHandler
                {
                    ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
                };
                using var customClient = new HttpClient(handler);
                
                var response = await customClient.PostAsJsonAsync($"{searchApiBaseUrl}/api/search", searchProductDto);
                if (!response.IsSuccessStatusCode)
                {
                    var errorContent = await response.Content.ReadAsStringAsync();
                    Console.WriteLine($"Failed to sync search embedding. Status: {response.StatusCode}, Error: {errorContent}");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Failed to sync search embedding for product {product.ProductId}: {ex.Message}");
            }
        }
    }
}
