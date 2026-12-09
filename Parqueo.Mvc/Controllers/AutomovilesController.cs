using Microsoft.AspNetCore.Mvc;
using Parqueo;
using Parqueo.Repositories;

namespace Parqueo.Mvc.Controllers;

[Route("automoviles")]
public sealed class AutomovilesController(IAutomovilRepository automoviles) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(
        [FromQuery] string? color,
        [FromQuery] int? anioDesde,
        [FromQuery] int? anioHasta,
        [FromQuery] string? fabricante,
        [FromQuery] string? tipo,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(new ValidationProblemDetails(ModelState));
        }

        if (anioDesde is < 1886 or > 2100 ||
            anioHasta is < 1886 or > 2100 ||
            (anioDesde.HasValue && anioHasta.HasValue && anioDesde > anioHasta))
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Rango de años inválido.",
                Detail = "Use años entre 1886 y 2100 y asegúrese de que el rango sea válido."
            });
        }

        ViewData["Color"] = color;
        ViewData["AnioDesde"] = anioDesde;
        ViewData["AnioHasta"] = anioHasta;
        ViewData["Fabricante"] = fabricante;
        ViewData["Tipo"] = tipo;

        var resultado = await automoviles.BuscarAsync(
            color, anioDesde, anioHasta, fabricante, tipo, cancellationToken);
        return View(resultado);
    }
}
