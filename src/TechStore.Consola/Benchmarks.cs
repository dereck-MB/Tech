using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using TechStore.Core;
using TechStore.Ado;
using TechStore.Ef;

namespace TechStore.Consola;

public static class Benchmarks
{
    private const int Repeticiones = 5;
    private static int _contador;

    private record Resultado(string Escenario, double Ado, double Ef, double? EfVar, string? EfVarNombre);

    // Ejecuta la accion 5 veces, descarta la primera (calentamiento) y promedia en ms
    private static double Medir(Action accion, Action? limpiar = null)
    {
        var tiempos = new List<double>();
        for (int i = 0; i < Repeticiones; i++)
        {
            var reloj = Stopwatch.StartNew();
            accion();
            reloj.Stop();
            limpiar?.Invoke();
            if (i > 0) tiempos.Add(reloj.Elapsed.TotalMilliseconds);
        }
        return tiempos.Average();
    }

    private static List<int> IdsAleatorios(int cantidad, int minId, int total, int semilla)
    {
        var rnd = new Random(semilla);
        return Enumerable.Range(0, cantidad).Select(_ => minId + rnd.Next(total)).ToList();
    }

    private static Producto NuevoProducto(int idCategoria) => new()
    {
        Codigo = "BENCH" + Interlocked.Increment(ref _contador).ToString("D9"),
        Nombre = "Producto de prueba",
        Precio = 100m,
        Stock = 10,
        IdCategoria = idCategoria
    };

    public static void Ejecutar(Config cfg,
        ProductoRepositorioAdo pa, VentaRepositorioAdo va,
        ProductoRepositorioEf pe, VentaRepositorioEf ve)
    {
        MostrarEntorno(cfg);

        var (minA, totalA) = Datos.RangoProductos(cfg.Ado);
        var (minE, totalE) = Datos.RangoProductos(cfg.Ef);
        int catA = Datos.PrimeraCategoria(cfg.Ado), catE = Datos.PrimeraCategoria(cfg.Ef);
        int cliA = Datos.PrimerCliente(cfg.Ado), cliE = Datos.PrimerCliente(cfg.Ef);
        Console.WriteLine($"Productos de prueba: ADO.NET={totalA:N0}, EF Core={totalE:N0}");
        if (totalA < 50000 || totalE < 50000)
            Console.WriteLine("AVISO: la practica pide al menos 50,000 productos en cada base.");
        Console.WriteLine();

        var res = new List<Resultado>();
        void Paso(string nombre) => Console.WriteLine($"Midiendo: {nombre} ...");

        // 1. Leer todos
        foreach (int n in new[] { 1000, 10000, 50000 })
        {
            string nombre = $"1. Leer {n:N0} productos";
            Paso(nombre);
            res.Add(new Resultado(nombre,
                Medir(() => pa.ObtenerPrimeros(n)),
                Medir(() => pe.ObtenerPrimeros(n)),
                Medir(() => pe.ObtenerPrimeros(n, true)), "AsNoTracking"));
        }

        // 2. Buscar por Id
        Paso("2. Buscar por Id (1,000)");
        var idsA = IdsAleatorios(1000, minA, totalA, 42);
        var idsE = IdsAleatorios(1000, minE, totalE, 42);
        res.Add(new Resultado("2. 1,000 busquedas por Id",
            Medir(() => { foreach (int id in idsA) pa.ObtenerPorId(id); }),
            Medir(() => { foreach (int id in idsE) pe.ObtenerPorId(id); }), null, null));

        // 3. Buscar con filtros
        Paso("3. Buscar con filtros (100)");
        res.Add(new Resultado("3. 100 busquedas texto+categoria",
            Medir(() => { for (int i = 0; i < 100; i++) pa.Buscar("Modelo 12", catA); }),
            Medir(() => { for (int i = 0; i < 100; i++) pe.Buscar("Modelo 12", catE); }), null, null));

        // 4. Insertar
        Paso("4. Insertar 1,000 productos");
        res.Add(new Resultado("4. Insertar 1,000 uno a uno",
            Medir(() => { for (int i = 0; i < 1000; i++) pa.Agregar(NuevoProducto(catA)); },
                  () => Datos.LimpiarBench(cfg.Ado)),
            Medir(() => { for (int i = 0; i < 1000; i++) pe.Agregar(NuevoProducto(catE)); },
                  () => Datos.LimpiarBench(cfg.Ef)), null, null));

        Paso("4b. Insertar 1,000 en bloque");
        res.Add(new Resultado("4b. Insertar 1,000 en bloque",
            Medir(() => pa.AgregarEnBloque(Enumerable.Range(0, 1000).Select(_ => NuevoProducto(catA)).ToList()),
                  () => Datos.LimpiarBench(cfg.Ado)),
            Medir(() => pe.AgregarEnBloque(Enumerable.Range(0, 1000).Select(_ => NuevoProducto(catE)).ToList()),
                  () => Datos.LimpiarBench(cfg.Ef)), null, null));

        // 5. Actualizacion masiva (+1% a una categoria)
        Paso("5. Actualizacion masiva");
        res.Add(new Resultado("5. AjustarPrecios (categoria completa)",
            Medir(() => pa.AjustarPrecios(catA, 1m)),
            Medir(() => pe.AjustarPrecios(catE, 1m)),
            Medir(() => pe.AjustarPreciosExecuteUpdate(catE, 1m)), "ExecuteUpdate"));

        // 6. Reporte
        Paso("6. Reporte por categoria");
        var desde = DateTime.Today.AddYears(-1);
        var hasta = DateTime.Now;
        res.Add(new Resultado("6. Reporte ventas por categoria",
            Medir(() => pa.ReporteVentasPorCategoria(desde, hasta)),
            Medir(() => pe.ReporteVentasPorCategoria(desde, hasta)), null, null));

        // 7. Venta transaccional: 100 ventas de 3 productos
        Paso("7. 100 ventas transaccionales");
        var ventasA = ArmarVentas(minA, totalA);
        var ventasE = ArmarVentas(minE, totalE);
        res.Add(new Resultado("7. 100 ventas de 3 productos",
            Medir(() => { foreach (var v in ventasA) va.RegistrarVenta(cliA, v); }),
            Medir(() => { foreach (var v in ventasE) ve.RegistrarVenta(cliE, v); }), null, null));

        Imprimir(res);
        GuardarCsv(res);
    }

    private static List<List<(int IdProducto, int Cantidad)>> ArmarVentas(int minId, int total)
    {
        var rnd = new Random(7);
        var ventas = new List<List<(int, int)>>();
        for (int i = 0; i < 100; i++)
        {
            var ids = new HashSet<int>();
            while (ids.Count < 3) ids.Add(minId + rnd.Next(total));
            ventas.Add(ids.Select(id => (id, 1)).ToList());
        }
        return ventas;
    }

    private static void MostrarEntorno(Config cfg)
    {
        double ram = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / 1024.0 / 1024 / 1024;
        Console.WriteLine("=== ENTORNO DE PRUEBA ===");
        Console.WriteLine($"Procesador : {Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER") ?? "n/d"} ({Environment.ProcessorCount} hilos)");
        Console.WriteLine($"RAM        : {ram:F1} GB");
        Console.WriteLine($"SO         : {RuntimeInformation.OSDescription}");
        Console.WriteLine($"Runtime    : {RuntimeInformation.FrameworkDescription}");
        Console.WriteLine($"SQL Server : {Datos.VersionSql(cfg.Ado)}");
#if DEBUG
        Console.WriteLine("\n*** ATENCION: esta compilado en DEBUG. Cambia a Release (Ctrl+F5) para medir. ***");
#else
        Console.WriteLine("Compilacion: Release");
#endif
        Console.WriteLine($"Metodo     : {Repeticiones} repeticiones, se descarta la 1a, promedio en ms\n");
    }

    private static void Imprimir(List<Resultado> res)
    {
        Console.WriteLine();
        Console.WriteLine($"{"Escenario",-40}{"ADO.NET (ms)",14}{"EF Core (ms)",14}   EF variante (ms)");
        Console.WriteLine(new string('-', 92));
        foreach (var r in res)
        {
            string variante = r.EfVar.HasValue ? $"{r.EfVar.Value:N1} ({r.EfVarNombre})" : "";
            Console.WriteLine($"{r.Escenario,-40}{r.Ado,14:N1}{r.Ef,14:N1}   {variante}");
        }
        Console.WriteLine();
    }

    private static void GuardarCsv(List<Resultado> res)
    {
        var inv = CultureInfo.InvariantCulture;
        var sb = new StringBuilder("Escenario,AdoMs,EfMs,EfVarianteMs,EfVarianteNombre\n");
        foreach (var r in res)
            sb.AppendLine(string.Join(",",
                $"\"{r.Escenario}\"", r.Ado.ToString("F2", inv), r.Ef.ToString("F2", inv),
                r.EfVar?.ToString("F2", inv) ?? "", r.EfVarNombre ?? ""));

        string archivo = $"resultados_rendimiento_{DateTime.Now:yyyyMMdd_HHmmss}.csv";
        File.WriteAllText(archivo, sb.ToString(), new UTF8Encoding(true));
        Console.WriteLine($"Resultados guardados en: {Path.GetFullPath(archivo)}");
    }
}
