namespace CasaCambio.Shared.DTOs;

public class CierreCajaMonedaDto
{
    public string Moneda { get; set; } = "";
    public decimal TotalCompras { get; set; }
    public decimal TotalVentas { get; set; }
    public decimal SaldoCaja { get; set; }
}
