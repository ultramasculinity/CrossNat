using CrossNat.Contracts;
using CrossNat.PairServer.Models;
using Microsoft.AspNetCore.Mvc;
using System.Collections.Concurrent;
using System.Collections.Generic;

namespace CrossNat.PairServer.Controllers
{
    [ApiController]
    [Route("[controller]")]
    public class PairingController : ControllerBase
    {
        private static object _lock = new();
        private const int Exirity = 25;
        private static ConcurrentDictionary<IpDto, DateTime> availableNodes = new();
        private static ConcurrentDictionary<IpDto, IpDto> reservedNodes = new();

        private readonly ILogger<PairingController> _logger;

        public PairingController(ILogger<PairingController> logger) => _logger = logger;

        [HttpPost(nameof(GetExitNode))]
        public ActionResult<IpDto> GetExitNode([FromBody] IpDto ip)
        {
            IpDto exitNode = default;
            foreach (var entry in availableNodes)
            {
                lock (_lock)
                {
                    availableNodes.Remove(entry.Key, out _);
                    if (entry.Value > DateTime.UtcNow)// still valid
                    {
                        reservedNodes[entry.Key] = ip;
                        exitNode = entry.Key;
                        break;
                    }
                }
            }

            return Ok(exitNode);
        }


        [HttpPost(nameof(GetClient))]
        public ActionResult<IpDto> GetClient([FromBody] IpDto ip)
        {
            if (!reservedNodes.Remove(ip, out IpDto client))
            {
                availableNodes[ip] = DateTime.UtcNow + TimeSpan.FromSeconds(Exirity);
            }
            return Ok(client);
        }

    }
}
