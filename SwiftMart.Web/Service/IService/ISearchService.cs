using SwiftMart.Web.Models;

namespace SwiftMart.Web.Service.IService
{
    public interface ISearchService
    {
        Task<ResponseDto?> SearchProductsAsync(string query);
    }
}
