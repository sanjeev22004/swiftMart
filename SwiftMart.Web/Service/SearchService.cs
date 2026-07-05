using SwiftMart.Web.Models;
using SwiftMart.Web.Service.IService;
using SwiftMart.Web.Utility;

namespace SwiftMart.Web.Service
{
    public class SearchService : ISearchService
    {
        private readonly IBaseService _baseService;
        
        public SearchService(IBaseService baseService)
        {
            _baseService = baseService;
        }

        public async Task<ResponseDto?> SearchProductsAsync(string query)
        {
            return await _baseService.SendAsync(new RequestDto()
            {
                ApiType = SD.ApiType.GET,
                Url = SD.SearchAPIBase + "/api/search?query=" + Uri.EscapeDataString(query)
            });
        }
    }
}
