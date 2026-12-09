using Microsoft.AspNetCore.Mvc;
using Parqueo.Repositories;

namespace Parqueo.Mvc.Controllers;

[Route("monitoreo")]
public sealed class MonitoreoController(
    IParqueoRepository parqueos,
    IIngresoAutomovilRepository ingresos,
    IConfiguration configuration) : Controller
{
    [HttpGet("")]
    public IActionResult Index()
    {
        ViewData["HubUrl"] = configuration["ParqueoApi:HubUrl"]
            ?? throw new InvalidOperationException(
                "Configure ParqueoApi:HubUrl para conectar SignalR con la API.");
        return View();
    }

    [HttpGet("provincias")]
    public async Task<IActionResult> ObtenerProvinciasAsync(
        CancellationToken cancellationToken)
    {
        var lista = await parqueos.ObtenerTodosAsync(cancellationToken);
        return Ok(lista.Select(item => item.NombreProvincia)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(item => item)
            .ToArray());
    }

    [HttpGet("parqueos")]
    public async Task<IActionResult> ObtenerParqueosAsync(
        [FromQuery] string provincia,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(provincia))
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Provincia requerida.",
                Detail = "Seleccione una provincia."
            });
        }

        var lista = await parqueos.BuscarAsync(
            provincia.Trim(), null, null, null, cancellationToken);
        return Ok(lista.OrderBy(item => item.Nombre).ToArray());
    }

    [HttpGet("datos")]
    public async Task<IActionResult> ObtenerDatosAsync(
        [FromQuery] int idParqueo,
        [FromQuery] DateOnly? fecha,
        [FromQuery] string? movimiento,
        CancellationToken cancellationToken)
    {
        var tipoMovimiento = movimiento?.Trim().ToLowerInvariant();
        if (idParqueo <= 0 ||
            fecha is null ||
            tipoMovimiento is not ("ingresos" or "salidas"))
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Filtros inválidos.",
                Detail = "Seleccione un parqueo, una fecha y un movimiento válido."
            });
        }

        var parqueo = await parqueos.ObtenerPorIdAsync(idParqueo, cancellationToken);
        if (parqueo is null)
        {
            return NotFound(new ProblemDetails
            {
                Title = "Parqueo no encontrado.",
                Detail = $"No existe un parqueo con identificador {idParqueo}."
            });
        }

        var estadisticas = await ingresos.ObtenerDesglosePorHoraAsync(
            idParqueo,
            fecha.Value.ToDateTime(TimeOnly.MinValue),
            tipoMovimiento == "ingresos",
            cancellationToken);

        return Ok(new
        {
            idParqueo,
            fecha = fecha.Value,
            movimiento = tipoMovimiento,
            horas = estadisticas
        });
    }

    [HttpGet("error")]
    public IActionResult Error() =>
        Problem("Ocurrió un error al mostrar el monitoreo de parqueos.");
}
