using CryptoTracker.API.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CryptoTracker.API.Controllers;

/// <summary>
/// Binance Testnet integration — SCOPE: authenticated (HMAC-SHA256 signed) account/balance
/// queries only, for administrators to verify Testnet credentials are configured correctly.
/// This controller and the trading bot do NOT place Testnet or real orders anywhere in this
/// application: the trading bot (see BotController/BotMonitorService) executes exclusively
/// against this application's own internal virtual portfolio ledger (PortfolioService).
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Admin")]
public class TestnetController : ControllerBase
{
    private readonly BinanceTestnetClient _binanceTestnetClient;

    public TestnetController(BinanceTestnetClient binanceTestnetClient)
    {
        _binanceTestnetClient = binanceTestnetClient;
    }

    /// <summary>
    /// Returns the configured Binance Testnet account's balances via a signed request.
    /// Diagnostic only — does not place, cancel, or query any order.
    /// </summary>
    [HttpGet("account")]
    public async Task<IActionResult> GetAccount()
    {
        try
        {
            var account = await _binanceTestnetClient.GetAccountAsync();
            return Ok(account);
        }
        catch (InvalidOperationException ex)
        {
            return StatusCode(StatusCodes.Status502BadGateway, new
            {
                message = ex.Message
            });
        }
    }
}