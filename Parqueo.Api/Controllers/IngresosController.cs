using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Parqueo.Api.Hubs;
using Parqueo.Repositories;
using Parqueo.Security;

namespace Parqueo.Api.Controllers;

[ApiController]
[Route("api/ingresos")]
public sealed class IngresosController(
    IIngresoAutomovilRepository ingresos,
    IHubContext<MonitoreoHub> hub) : ControllerBase
{
    [HttpGet("{consecutivo:int}", Name = "ObtenerIngreso")]
    [ProducesResponseType<IngresoAutomovil>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IngresoAutomovil>> ObtenerAsync(
        int consecutivo,
        CancellationToken cancellationToken)
    {
        var ingreso = await ingresos.ObtenerPorIdAsync(consecutivo, cancellationToken);
        return ingreso is null ? NotFound() : Ok(ingreso);
    }

    [HttpPost]
    [Authorize(Roles = ParqueoRoles.CajeroOAdministrador)]
    [ProducesResponseType<IngresoAutomovil>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IngresoAutomovil>> RegistrarIngresoAsync(
        [FromBody] RegistrarIngresoRequest request,
        CancellationToken cancellationToken)
    {
        if (request.FechaHoraEntrada == default)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Fecha de entrada inválida.",
                Detail = "Debe especificar la fecha y hora de entrada."
            });
        }

        var ingreso = new IngresoAutomovil
        {
            IdParqueo = request.IdParqueo,
            IdAutomovil = request.IdAutomovil,
            FechaHoraEntrada = request.FechaHoraEntrada
        };

        try
        {
            await ingresos.CrearAsync(ingreso, cancellationToken);
        }
        catch (ArgumentException exception)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "No se pudo registrar el ingreso.",
                Detail = exception.Message
            });
        }

        await NotificarMovimientoAsync(
            ingreso.IdParqueo, ingreso.FechaHoraEntrada, "ingresos", cancellationToken);
        return CreatedAtRoute(
            "ObtenerIngreso",
            new { consecutivo = ingreso.Consecutivo },
            ingreso);
    }

    [HttpPut("{consecutivo:int}/salida")]
    [Authorize(Roles = ParqueoRoles.CajeroOAdministrador)]
    [ProducesResponseType<IngresoAutomovil>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<IngresoAutomovil>> RegistrarSalidaAsync(
        int consecutivo,
        [FromBody] RegistrarSalidaRequest request,
        CancellationToken cancellationToken)
    {
        if (request.FechaHoraSalida == default)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Fecha de salida inválida.",
                Detail = "Debe especificar la fecha y hora de salida."
            });
        }

        var ingreso = await ingresos.ObtenerPorIdAsync(consecutivo, cancellationToken);
        if (ingreso is null)
        {
            return NotFound();
        }

        if (ingreso.FechaHoraSalida is not null)
        {
            return Conflict(new ProblemDetails
            {
                Title = "La salida ya fue registrada.",
                Detail = "Un ingreso cerrado no puede recibir otra salida."
            });
        }

        ingreso.FechaHoraSalida = request.FechaHoraSalida;
        try
        {
            await ingresos.ActualizarAsync(ingreso, cancellationToken);
        }
        catch (ArgumentException exception)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "No se pudo registrar la salida.",
                Detail = exception.Message
            });
        }

        await NotificarMovimientoAsync(
            ingreso.IdParqueo, request.FechaHoraSalida, "salidas", cancellationToken);
        return Ok(ingreso);
    }

    private Task NotificarMovimientoAsync(
        int idParqueo,
        DateTime momento,
        string movimiento,
        CancellationToken cancellationToken) =>
        hub.Clients.Group(MonitoreoHub.GrupoParqueo(idParqueo))
            .SendAsync("MovimientoActualizado", new MovimientoParqueo(
                idParqueo,
                DateOnly.FromDateTime(momento),
                movimiento), cancellationToken);
}

public sealed class RegistrarIngresoRequest
{
    [Range(1, int.MaxValue)]
    public int IdParqueo { get; init; }

    [Range(1, int.MaxValue)]
    public int IdAutomovil { get; init; }

    public DateTime FechaHoraEntrada { get; init; }
}

public sealed class RegistrarSalidaRequest
{
    public DateTime FechaHoraSalida { get; init; }
}

public sealed record MovimientoParqueo(
    int IdParqueo,
    DateOnly Fecha,
    string Movimiento);
