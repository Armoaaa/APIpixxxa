using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using PizzeriaDigital.Shared.Dtos;
using Xunit;

namespace PizzeriaDigital.Backend.Tests;

public class ValidacionSolicitudesTests
{
    [Fact]
    public void RegistroRechazaContrasenaCorta()
    {
        RegistrarClienteRequest solicitud = new RegistrarClienteRequest
        {
            Nombre = "Ana",
            Email = "ana@example.com",
            Password = "corta",
            Direccion = "Calle 123"
        };

        List<ValidationResult> errores = Validar(solicitud);

        Assert.Contains(errores, error =>
            error.MemberNames.Contains(nameof(RegistrarClienteRequest.Password)));
    }

    [Fact]
    public void PedidoRechazaListaDeItemsVacia()
    {
        CrearPedidoRequest solicitud = new CrearPedidoRequest(
            new List<ItemPedidoRequest>());

        List<ValidationResult> errores = Validar(solicitud);

        Assert.Contains(errores, error =>
            error.MemberNames.Contains(nameof(CrearPedidoRequest.Items)));
    }

    [Fact]
    public void AltaPedidoAdministradorRechazaClienteInvalido()
    {
        CrearPedidoAdministradorRequest solicitud =
            new CrearPedidoAdministradorRequest
            {
                ClienteId = 0,
                Items = new List<ItemPedidoRequest>
                {
                    new ItemPedidoRequest(1, 1)
                }
            };

        List<ValidationResult> errores = Validar(solicitud);

        Assert.Contains(errores, error =>
            error.MemberNames.Contains(
                nameof(CrearPedidoAdministradorRequest.ClienteId)));
    }

    [Fact]
    public void ValidacionMvcDePedidoNoFallaConMetadatosDeRecord()
    {
        ServiceProvider servicios = new ServiceCollection()
            .AddLogging()
            .AddControllers()
            .Services
            .BuildServiceProvider();

        DefaultHttpContext httpContext = new DefaultHttpContext
        {
            RequestServices = servicios
        };
        ActionContext contexto = new ActionContext(
            httpContext,
            new RouteData(),
            new ActionDescriptor(),
            new ModelStateDictionary());

        servicios
            .GetRequiredService<IObjectModelValidator>()
            .Validate(
                contexto,
                validationState: null,
                prefix: string.Empty,
                new CrearPedidoRequest(
                    new List<ItemPedidoRequest> { new ItemPedidoRequest(0, 0) }));

        Assert.False(contexto.ModelState.IsValid);
        servicios.Dispose();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public void ItemPedidoRechazaCantidadesFueraDeRango(int cantidad)
    {
        ItemPedidoRequest solicitud = new ItemPedidoRequest(1, cantidad);

        Assert.NotEmpty(Validar(solicitud));
    }

    [Fact]
    public void AltaPizzaRechazaPrecioCero()
    {
        CrearPizzaRequest solicitud = new CrearPizzaRequest
        {
            Nombre = "Pizza prueba",
            Tamano = "Grande",
            Precio = 0,
            Ingredientes = new List<string> { "Muzzarella" }
        };

        Assert.NotEmpty(Validar(solicitud));
    }

    private static List<ValidationResult> Validar(object solicitud)
    {
        List<ValidationResult> errores = new List<ValidationResult>();
        Validator.TryValidateObject(
            solicitud,
            new ValidationContext(solicitud),
            errores,
            validateAllProperties: true);
        return errores;
    }
}
