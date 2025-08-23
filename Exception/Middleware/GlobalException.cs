using System;

namespace Ecom.Exception.Middleware
{
    public class GlobalException(RequestDelegate next)
    {
        public async Task InvokeAsync(HttpContext context)
        {
            string message = " internal server error";
            int statusCode = (int)HttpStatusCode.InternalServerError;
            string title = "error";

            try
            {
                await next(context);

                if(context.Response.StatusCode == StatusCode.Status429TooManyRequests)
                {
                    title = "warning";
                    message = "Too many request made ";
                    satusCode = (int)StatusCode.Status429TooManyRequests;
                    await ModifyHeader(context, title, message, statusCode);
                }

                //check for 401
                //403
            }
            catch(Exception ex)
            {
                LogException.LogExceptions(ex);

                //id exception is timeout
                if(ex is TaskCanceledException || ex is TimeoutException)
                {
                    tile = "out of time";
                    message = " request timeout... timeout";
                    statusCode = statusCode.Status408RequestTimeout;
                }
                // do default exception
                await ModifyHeader(context, title, message, statusCode);
            }
        }

        private async Task ModifyHeader(HttpContext context, string title, string message, int statusCode)
        {
            //display message to clinet

            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync(JsonSerializer.Serialize(new ProblemDetails()
            {
                    Detail =message,
                    Status= statusCode,
                    Title=title

            })CancellationToken.None);
        }
    }

}