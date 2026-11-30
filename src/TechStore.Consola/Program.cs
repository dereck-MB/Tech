using System.Text;
using TechStore.Ado;
using TechStore.Consola;
using TechStore.Core;
using TechStore.Ef;

Console.OutputEncoding = Encoding.UTF8;

var cfg = Config.Cargar();
var prodAdo = new ProductoRepositorioAdo(cfg.Ado);
var ventaAdo = new VentaRepositorioAdo(cfg.Ado);
var prodEf = new ProductoRepositorioEf(cfg.Ef);
var ventaEf = new VentaRepositorioEf(cfg.Ef);

bool usarEf = false;
// La consola solo conoce las interfaces: cambiar de tecnologia no cambia el codigo
IProductoRepositorio Productos() => usarEf ? prodEf : prodAdo;
IVentaRepositorio Ventas() => usarEf ? ventaEf : ventaAdo;
string Cs() => usarEf ? cfg.Ef : cfg.Ado;
string Tecnologia() => usarEf ? "EF Core" : "ADO.NET";

while (true)
{
    Console.WriteLine();
    Console.WriteLine($"===== TECHSTORE  |  Tecnologia activa: {Tecnologia()} =====");
    Console.WriteLine(" 1. Cambiar tecnologia (ADO.NET / EF Core)");
    Console.WriteLine(" 2. Listar los primeros 10 productos");
    Console.WriteLine(" 3. Buscar productos (texto + categoria)");
    Console.WriteLine(" 4. Demo CRUD (agregar, leer, actualizar, eliminar)");
    Console.WriteLine(" 5. Registrar una venta");
    Console.WriteLine(" 6. Venta con ROLLBACK por falta de stock");
    Console.WriteLine(" 7. Reporte de ventas por categoria");
    Console.WriteLine(" 8. Ver el SQL que genera EF para el reporte");
    Console.WriteLine(" 9. Pruebas de rendimiento");
    Console.WriteLine("10. Metricas de codigo (lineas)");
    Console.WriteLine(" 0. Salir");
    Console.Write("Opcion: ");

    try
    {
        switch (Console.ReadLine()?.Trim())
        {
            case "1": usarEf = !usarEf; break;
            case "2": ListarPrimeros(); break;
            case "3": Buscar(); break;
            case "4": DemoCrud(); break;
            case "5": DemoVenta(); break;
            case "6": DemoRollback(); break;
            case "7": Reporte(); break;
            case "8": Console.WriteLine(prodEf.SqlDelReporte(DateTime.Today.AddYears(-1), DateTime.Now)); break;
            case "9":
                Benchmarks.Ejecutar(cfg, prodAdo, ventaAdo, prodEf, ventaEf);
                break;
            case "10": Metricas.Mostrar(); break;
            case "0": return;
            default: Console.WriteLine("Opcion invalida."); break;
        }
    }
    catch (Exception ex)
    {
        Console.WriteLine($"\nERROR: {ex.Message}");
        if (ex.InnerException != null) Console.WriteLine($"  Detalle: {ex.InnerException.Message}");
    }
}

void Imprimir(IEnumerable<Producto> lista)
{
    Console.WriteLine($"{"Id",8} {"Codigo",-10} {"Nombre",-32} {"Precio",10} {"Stock",6} {"Cat",4}");
    foreach (var p in lista)
        Console.WriteLine($"{p.IdProducto,8} {p.Codigo,-10} {p.Nombre,-32} {p.Precio,10:N2} {p.Stock,6} {p.IdCategoria,4}");
}

void ListarPrimeros() => Imprimir(Productos().ObtenerPrimeros(10));

void Buscar()
{
    Console.Write("Texto del nombre (vacio = todos): ");
    string texto = Console.ReadLine() ?? "";
    Console.Write("Id de categoria (vacio = todas): ");
    int? cat = int.TryParse(Console.ReadLine(), out int c) ? c : null;

    var lista = Productos().Buscar(texto, cat);
    Imprimir(lista.Take(20));
    Console.WriteLine($"{lista.Count:N0} resultado(s); se muestran hasta 20.");
}

void DemoCrud()
{
    var repo = Productos();
    int cat = Datos.PrimeraCategoria(Cs());

    var nuevo = new Producto
    {
        Codigo = "DEMO" + DateTime.Now.ToString("HHmmssfff"),
        Nombre = "Producto de demostracion",
        Precio = 1500m,
        Stock = 10,
        IdCategoria = cat
    };
    int id = repo.Agregar(nuevo);
    Console.WriteLine($"CREATE : producto creado con Id {id}");
    Console.WriteLine($"READ   : {repo.ObtenerPorId(id)?.Nombre}");

    var editado = repo.ObtenerPorId(id)!;
    editado.Precio = 1799.99m;
    Console.WriteLine($"UPDATE : {repo.Actualizar(editado)} -> precio {repo.ObtenerPorId(id)?.Precio:N2}");
    Console.WriteLine($"DELETE : {repo.Eliminar(id)}");

    int conVentas = Datos.ProductoConVentas(Cs());
    Console.WriteLine($"DELETE de un producto con ventas (Id {conVentas}):");
    Console.WriteLine($"         resultado = {repo.Eliminar(conVentas)}");
}

void DemoVenta()
{
    var repo = Productos();
    var (min, _) = Datos.RangoProductos(Cs());
    int a = min + 10, b = min + 20;
    int cliente = Datos.PrimerCliente(Cs());

    Console.WriteLine($"Stock antes  : producto {a} = {repo.ObtenerPorId(a)!.Stock}, producto {b} = {repo.ObtenerPorId(b)!.Stock}");
    int idVenta = Ventas().RegistrarVenta(cliente, new List<(int, int)> { (a, 2), (b, 1) });
    Console.WriteLine($"Venta registrada con Id {idVenta}");
    Console.WriteLine($"Stock despues: producto {a} = {repo.ObtenerPorId(a)!.Stock}, producto {b} = {repo.ObtenerPorId(b)!.Stock}");
}

void DemoRollback()
{
    var repo = Productos();
    var (min, _) = Datos.RangoProductos(Cs());
    int a = min + 100, b = min + 200;
    int cliente = Datos.PrimerCliente(Cs());

    int stockA = repo.ObtenerPorId(a)!.Stock;
    int stockB = repo.ObtenerPorId(b)!.Stock;
    int ventasAntes = Datos.ContarVentas(Cs());
    Console.WriteLine($"Antes   : ventas = {ventasAntes:N0}, stock A ({a}) = {stockA}, stock B ({b}) = {stockB}");
    Console.WriteLine($"Intento : vender 1 de A y {stockB + 1} de B (mas de lo disponible)...");

    try
    {
        Ventas().RegistrarVenta(cliente, new List<(int, int)> { (a, 1), (b, stockB + 1) });
        Console.WriteLine("La venta se registro (esto NO deberia pasar).");
    }
    catch (InvalidOperationException ex)
    {
        Console.WriteLine($"Rechazada: {ex.Message}");
    }

    int ventasDespues = Datos.ContarVentas(Cs());
    int stockADespues = repo.ObtenerPorId(a)!.Stock;
    Console.WriteLine($"Despues : ventas = {ventasDespues:N0}, stock A ({a}) = {stockADespues}");
    Console.WriteLine(ventasAntes == ventasDespues && stockA == stockADespues
        ? "ROLLBACK correcto: no se guardo nada."
        : "ERROR: quedaron cambios guardados.");
}

void Reporte()
{
    var datos = Productos().ReporteVentasPorCategoria(DateTime.Today.AddYears(-1), DateTime.Now);
    Console.WriteLine($"{"Categoria",-16}{"Unidades",10}{"Total vendido",18}");
    foreach (var r in datos)
        Console.WriteLine($"{r.Categoria,-16}{r.UnidadesVendidas,10:N0}{r.TotalVendido,18:N2}");
}
