namespace TechStore.Core;

public interface IProductoRepositorio
{
    List<Producto> ObtenerTodos();
    Producto? ObtenerPorId(int id);
    // Filtros combinados: texto en el nombre y, opcionalmente, categoria
    List<Producto> Buscar(string texto, int? idCategoria);
    int Agregar(Producto producto);          // devuelve el nuevo Id
    bool Actualizar(Producto producto);
    bool Eliminar(int id);                   // false si el producto tiene ventas
    // Actualizacion masiva: sube o baja precios de una categoria
    int AjustarPrecios(int idCategoria, decimal porcentaje);
    List<ReporteCategoria> ReporteVentasPorCategoria(
        DateTime desde, DateTime hasta);

    // Metodos agregados (la practica permite agregar, no quitar)
    List<Producto> ObtenerPrimeros(int cantidad);
    int AgregarEnBloque(List<Producto> productos);
}

public interface IVentaRepositorio
{
    // TRANSACCIONAL: si un producto no tiene stock suficiente,
    // no se guarda NADA (ni la venta, ni los detalles, ni el stock).
    // Ante falta de stock lanza InvalidOperationException.
    int RegistrarVenta(int idCliente,
        List<(int IdProducto, int Cantidad)> items);
}
