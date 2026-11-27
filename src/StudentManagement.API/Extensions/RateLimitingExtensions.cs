using System.Net;
using System.Text.Json;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using StudentManagement.Application.Common.Models;

namespace StudentManagement.API.Extensions
{
    public static class RateLimitingExtensions
    {
        public const string GeneralPolicy = "general-limiter";
        public const string AuthPolicy = "auth-limiter";

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        public static IServiceCollection AddEnterpriseRateLimiting(this IServiceCollection services)
        {
            services.AddRateLimiter(options =>
            {
                options.RejectionStatusCode = (int)HttpStatusCode.TooManyRequests;

                // 1. General Policy: 100 requests per minute per IP / client
                options.AddPolicy(GeneralPolicy, httpContext =>
                {
                    var clientIp = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                    return RateLimitPartition.GetFixedWindowLimiter(
                        partitionKey: clientIp,
                        factory: _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = 100,
                            Window = TimeSpan.FromMinutes(1),
                            QueueLimit = 5,
                            QueueProcessingOrder = QueueProcessingOrder.OldestFirst
                        });
                });

                // 2. Strict Auth Policy (Brute-force protection): 10 requests per minute per IP
                options.AddPolicy(AuthPolicy, httpContext =>
                {
                    var clientIp = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                    return RateLimitPartition.GetFixedWindowLimiter(
                        partitionKey: clientIp,
                        factory: _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = 10,
                            Window = TimeSpan.FromMinutes(1),
                            QueueLimit = 0
                        });
                });

                options.OnRejected = async (context, token) =>
                {
                    context.HttpContext.Response.ContentType = "application/json";
                    var payload = ApiResponse<object>.FailureResult(
                        "Too many requests. Please slow down.",
                        new Dictionary<string, string[]>
                        {
                            { "RateLimit", new[] { "Rate limit quota exceeded." } }
                        });
                    await context.HttpContext.Response.WriteAsync(
                        JsonSerializer.Serialize(payload, JsonOptions),
                        token);
                };
            });

            return services;
        }
    }
}
