using BlazorServerChat2.Data;
using BlazorServerChat2.Shared.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace BlazorServerChat2.Controllers;

/// <summary>
/// ネタ帳API
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = "ApiPolicy")]
[EnableRateLimiting("api")]
public class NetaController(ApplicationDbContext context) : ControllerBase
{
    /// <summary>
    /// ネタ一覧を取得
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<List<NetaDto>>> GetNetas()
    {
        var netas = await context.NetaMastar
            .AsNoTracking()
            .OrderByDescending(n => n.CreateDate)
            .Select(n => new NetaDto
            {
                NetaId = n.NetaId,
                Neta = n.Neta,
                CreateDate = n.CreateDate
            })
            .ToListAsync(HttpContext.RequestAborted);

        return Ok(netas);
    }

    /// <summary>
    /// ネタを追加
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<NetaDto>> AddNeta([FromBody] AddNetaRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Neta))
        {
            return BadRequest("ネタを入力してください");
        }

        var neta = new NetaMastar
        {
            Neta = request.Neta,
            CreateDate = DateTime.Now
        };

        context.NetaMastar.Add(neta);
        await context.SaveChangesAsync(HttpContext.RequestAborted);

        return Ok(new NetaDto
        {
            NetaId = neta.NetaId,
            Neta = neta.Neta,
            CreateDate = neta.CreateDate
        });
    }
}

/// <summary>
/// ネタ追加リクエスト
/// </summary>
public class AddNetaRequest
{
    /// <summary>
    /// ネタ内容
    /// </summary>
    public string? Neta { get; set; }
}
