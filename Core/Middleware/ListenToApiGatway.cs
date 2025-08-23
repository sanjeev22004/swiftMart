namespace Ecom.Core.Middleware
{
    public class ListenToApiGateway(RequestDelegate next)
    {   
        //why always async
        public async Task InvokeAsync(HttpContex context)
        {
            var signedHeader = context.Request.Header["Api-Gateway"];

            if (signedHeader.FirstOrDefault is null)
            {
                context.Response.StatusCode = StatusCode.Status503ServiceUnavailable;
                await context.Response.WriteAsync("service not available");
                return;
            }
            else
            {
                await next(context);
            }
        }
    }
}