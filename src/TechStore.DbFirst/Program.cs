using Microsoft.EntityFrameworkCore;
using TechStore.DbFirst.Models;

using var db = new TechStoreDbContext();

Console.WriteLine($"Productos en TechStoreDB: {db.Producto.Count():N0}");
Console.WriteLine("Los 5 mas caros (consulta sobre el modelo generado por Scaffold):");

var caros = db.Producto
    .Where(p => p.Precio > 9000)
    .OrderByDescending(p => p.Precio)
    .Take(5)
    .ToList();

foreach (var p in caros)
    Console.WriteLine($"  {p.Codigo}  {p.Nombre,-28} {p.Precio,10:N2}");
