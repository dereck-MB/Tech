namespace TechStore.Consola;

// Parte F: cuenta lineas de codigo (sin lineas en blanco ni comentarios)
public static class Metricas
{
    private static readonly string[] Ado =
    {
        "src/TechStore.Ado/ProductoRepositorioAdo.cs",
        "src/TechStore.Ado/VentaRepositorioAdo.cs",
        "src/TechStore.Ado/ParametrosAdo.cs"
    };

    private static readonly string[] Ef =
    {
        "src/TechStore.Ef/ProductoRepositorioEf.cs",
        "src/TechStore.Ef/VentaRepositorioEf.cs",
        "src/TechStore.Ef/TechStoreContext.cs"
    };

    private static string? BuscarRaiz()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "TechStore.sln")))
            dir = dir.Parent;
        return dir?.FullName;
    }

    private static int Contar(string archivo)
        => File.ReadLines(archivo)
               .Select(l => l.Trim())
               .Count(l => l.Length > 0 && !l.StartsWith("//") && !l.StartsWith("/*") && !l.StartsWith("*"));

    public static void Mostrar()
    {
        string? raiz = BuscarRaiz();
        if (raiz == null)
        {
            Console.WriteLine("No encontre TechStore.sln subiendo desde la carpeta del ejecutable.");
            return;
        }

        Console.WriteLine("=== LINEAS DE CODIGO (sin blancos ni comentarios) ===");
        int totalAdo = Reportar("ADO.NET", Ado, raiz);
        int totalEf = Reportar("EF Core", Ef, raiz);
        Console.WriteLine($"\nTotal ADO.NET: {totalAdo}   Total EF Core: {totalEf}");
        Console.WriteLine("Nota: el total de EF incluye TechStoreContext (mapeo); el de ADO incluye el helper de parametros.");
    }

    private static int Reportar(string titulo, string[] archivos, string raiz)
    {
        Console.WriteLine($"\n{titulo}:");
        int total = 0;
        foreach (var rel in archivos)
        {
            int n = Contar(Path.Combine(raiz, rel));
            total += n;
            Console.WriteLine($"  {Path.GetFileName(rel),-32}{n,6}");
        }
        return total;
    }
}
