using Microsoft.EntityFrameworkCore;
using TechStore.Core;

namespace TechStore.Ef;

public class ProductoRepositorioEf : IProductoRepositorio
{
    private readonly string _cs;

    public ProductoRepositorioEf(string cadenaConexion) => _cs = cadenaConexion;

    private TechStoreContext Nuevo() => new(_cs);

    // Con seguimiento de cambios (comportamiento por defecto de EF)
    public List<Producto> ObtenerTodos() => ObtenerTodos(false);

    public List<Producto> ObtenerTodos(bool sinSeguimiento)
    {
        using var db = Nuevo();
        IQueryable<Producto> q = db.Productos.OrderBy(p => p.IdProducto);
        if (sinSeguimiento) q = q.AsNoTracking();
        return q.ToList();
    }

    public List<Producto> ObtenerPrimeros(int cantidad) => ObtenerPrimeros(cantidad, false);

    public List<Producto> ObtenerPrimeros(int cantidad, bool sinSeguimiento)
    {
        using var db = Nuevo();
        IQueryable<Producto> q = db.Productos.OrderBy(p => p.IdProducto).Take(cantidad);
        if (sinSeguimiento) q = q.AsNoTracking();
        return q.ToList();
    }

    public Producto? ObtenerPorId(int id)
    {
        using var db = Nuevo();
        return db.Productos.Find(id);
    }

    public List<Producto> Buscar(string texto, int? idCategoria)
    {
        using var db = Nuevo();
        var q = db.Productos.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(texto))
        {
            string t = texto.Trim();
            q = q.Where(p => p.Nombre.Contains(t));
        }
        if (idCategoria.HasValue)
            q = q.Where(p => p.IdCategoria == idCategoria.Value);
        return q.OrderBy(p => p.Nombre).ToList();
    }

    public int Agregar(Producto producto)
    {
        using var db = Nuevo();
        db.Productos.Add(producto);
        db.SaveChanges();
        return producto.IdProducto;
    }

    public int AgregarEnBloque(List<Producto> productos)
    {
        using var db = Nuevo();
        db.Productos.AddRange(productos);
        db.SaveChanges();
        return productos.Count;
    }

    public bool Actualizar(Producto producto)
    {
        using var db = Nuevo();
        var actual = db.Productos.Find(producto.IdProducto);
        if (actual == null) return false;
        actual.Codigo = producto.Codigo;
        actual.Nombre = producto.Nombre;
        actual.Precio = producto.Precio;
        actual.Stock = producto.Stock;
        actual.IdCategoria = producto.IdCategoria;
        db.SaveChanges();
        return true;
    }

    public bool Eliminar(int id)
    {
        using var db = Nuevo();
        if (db.DetallesVenta.Any(d => d.IdProducto == id))
        {
            Console.WriteLine($"No se puede eliminar el producto {id}: tiene ventas registradas.");
            return false;
        }
        var actual = db.Productos.Find(id);
        if (actual == null) return false;
        db.Productos.Remove(actual);
        try
        {
            db.SaveChanges();
            return true;
        }
        catch (DbUpdateException)
        {
            Console.WriteLine($"No se puede eliminar el producto {id}: tiene ventas registradas.");
            return false;
        }
    }

    // Version 1: carga las entidades, las modifica y guarda
    public int AjustarPrecios(int idCategoria, decimal porcentaje)
    {
        ValidarPorcentaje(porcentaje);
        decimal factor = 1 + porcentaje / 100m;
        using var db = Nuevo();
        var lista = db.Productos.Where(p => p.IdCategoria == idCategoria).ToList();
        foreach (var p in lista)
            p.Precio = Math.Round(p.Precio * factor, 2, MidpointRounding.AwayFromZero);
        return db.SaveChanges();
    }

    // Version 2: un solo UPDATE en el servidor (EF Core 7+)
    public int AjustarPreciosExecuteUpdate(int idCategoria, decimal porcentaje)
    {
        ValidarPorcentaje(porcentaje);
        decimal factor = 1 + porcentaje / 100m;
        using var db = Nuevo();
        return db.Productos
            .Where(p => p.IdCategoria == idCategoria)
            .ExecuteUpdate(s => s.SetProperty(p => p.Precio, p => Math.Round(p.Precio * factor, 2)));
    }

    private static void ValidarPorcentaje(decimal porcentaje)
    {
        if (porcentaje <= -100)
            throw new ArgumentOutOfRangeException(nameof(porcentaje), "El porcentaje debe ser mayor a -100.");
    }

    private static IQueryable<ReporteCategoria> ConsultaReporte(
        TechStoreContext db, DateTime desde, DateTime hasta)
        => db.DetallesVenta
            .AsNoTracking()
            .Where(d => d.Venta!.Fecha >= desde && d.Venta.Fecha <= hasta)
            .GroupBy(d => d.Producto!.Categoria!.Nombre)
            .OrderBy(g => g.Key)
            .Select(g => new ReporteCategoria
            {
                Categoria = g.Key,
                UnidadesVendidas = g.Sum(x => x.Cantidad),
                TotalVendido = g.Sum(x => x.Cantidad * x.PrecioUnitario)
            });

    public List<ReporteCategoria> ReporteVentasPorCategoria(DateTime desde, DateTime hasta)
    {
        using var db = Nuevo();
        return ConsultaReporte(db, desde, hasta).ToList();
    }

    // SQL que genera EF para el reporte (para pegar en el informe)
    public string SqlDelReporte(DateTime desde, DateTime hasta)
    {
        using var db = Nuevo();
        return ConsultaReporte(db, desde, hasta).ToQueryString();
    }
}
