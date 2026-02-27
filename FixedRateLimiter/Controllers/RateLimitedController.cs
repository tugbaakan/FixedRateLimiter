using Microsoft.AspNetCore.Mvc;
using StackExchange.Redis;
using System.Net.Http.Headers;
using System.Text;

namespace FixedRateLimiter.Controllers
{

    [ApiController]
    [Route("api/[controller]")]
    public class RateLimitedController : ControllerBase
    {

        private readonly IDatabase _db;

        public RateLimitedController(IConnectionMultiplexer mux)
        {
            _db = mux.GetDatabase();
        }

        [HttpPost("simple")]
        public async Task<IActionResult> Simple([FromHeader]string authorization)
        {
            var encoded = string.Empty;
            if(!string.IsNullOrEmpty(authorization)) 
                encoded = AuthenticationHeaderValue.Parse(authorization).Parameter;
            if (string.IsNullOrEmpty(encoded)) 
                return new UnauthorizedResult();
            var apiKey = Encoding.UTF8.GetString(Convert.FromBase64String(encoded)).Split(':')[0];

            var script = Scripts.RateLimitScript;
            var key = $"{Request.Path.Value}:{apiKey}:{DateTime.UtcNow:hh:mm}";
            var res = await _db.ScriptEvaluateAsync(script
                , new {key = new RedisKey(key), expiry = 60, maxRequests = 10});

            if ((int) res == 1)
                return new StatusCodeResult(429);

            return Ok();

        }

        
        [HttpPost]
        [HttpGet]
        [Route("sliding")]
        public async Task<IActionResult> Sliding([FromHeader]string authorization)
        {
            var encoded = string.Empty;
            if(!string.IsNullOrEmpty(authorization)) 
                encoded = AuthenticationHeaderValue.Parse(authorization).Parameter;
            if (string.IsNullOrEmpty(encoded)) 
                return new UnauthorizedResult();
            var apiKey = Encoding.UTF8.GetString(Convert.FromBase64String(encoded)).Split(':')[0];

            var script = Scripts.SlidingRateLimiterScript;
            var key = $"{Request.Path.Value}:{apiKey}";
            var current_sec = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var current_micro = DateTimeOffset.UtcNow.Microsecond;

            var limited = await _db.ScriptEvaluateAsync(script,
                new {key = new RedisKey(key), window = 30, max_requests = 10
                , current_sec = current_sec
                , current_micro = current_micro
                });

            if ((int) limited == 1)
                return new StatusCodeResult(429);
            
            return Ok();
        }


    }
}
