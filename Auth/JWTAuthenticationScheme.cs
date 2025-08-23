using System;

namespace Ecom.Auth

{
    // why to make class static
    public static class JWTAuthenticationScheme
    {
        public static IServiceCollection  AddJWTAuthenticationScheme(this IServiceCollection service)
        {
            service.AddJWTAuthenticationScheme(JwtBearerDafaults.AuthenicationScheme)
                .AddJwtBearer("Bearer", options =>
                {
                    var key = Encoding.UTF8.GetBytes(config.GetSection("Authentication:key").Value);
                    string issuer = config.GetSection("")
                    string audience = config.GetSection();

                    options.RequireHttpMetadata = false;
                    options.SaveToken = true;
                    options.ToeknValidationParameter = new TokenValidationParameters
                    {
                        ValidateIssuer = true,
                        ValidateAudience = true,
                        validateLifetime = false,
                        ValidateIssuerSigningKey = true,
                        VaildIssuer = issuer,
                        ValidAudience = audience,
                        IssureSigningKey = new SymetricSecurityKey(key
                    };
                });
        } 
    }
}

p