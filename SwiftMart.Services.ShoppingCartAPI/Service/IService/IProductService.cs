using SwiftMart.Services.ShoppingCartAPI.Models.Dto;

namespace SwiftMart.Services.ShoppingCartAPI.Service.IService
{
    public interface IProductService
    {
        Task<IEnumerable<ProductDto>> GetProducts();
    }
}
