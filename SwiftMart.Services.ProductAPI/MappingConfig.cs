using AutoMapper;
using SwiftMart.Services.ProductAPI.Models;
using SwiftMart.Services.ProductAPI.Models.Dto;

namespace SwiftMart.Services.ProductAPI
{
    public class MappingConfig
    {
        public static MapperConfiguration RegisterMaps()
        {
            var mappingConfig = new MapperConfiguration(config =>
            {
                config.CreateMap<ProductDto, Product>().ReverseMap();
            });
            return mappingConfig;
        }
    }
}
