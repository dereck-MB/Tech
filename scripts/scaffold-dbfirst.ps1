# Crea el proyecto Database First (src\TechStore.DbFirst) a partir de TechStoreDB.
# Requisito: TechStoreDB ya creada con sql\TechStoreDB.sql.
# Uso (desde la raiz del repo):
#   powershell -ExecutionPolicy Bypass -File scripts\scaffold-dbfirst.ps1

$ErrorActionPreference = "Stop"
$raiz = Split-Path -Parent $PSScriptRoot
$proy = Join-Path $raiz "src\TechStore.DbFirst"
$cs   = "Server=.\SQLEXPRESS;Database=TechStoreDB;Trusted_Connection=True;TrustServerCertificate=True;"

New-Item -ItemType Directory -Force -Path $proy | Out-Null

@'
<Project Sdk="Microsoft.NET.Sdk">

  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net8.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="Microsoft.EntityFrameworkCore.SqlServer" Version="8.0.*" />
    <PackageReference Include="Microsoft.EntityFrameworkCore.Design" Version="8.0.*" />
  </ItemGroup>

</Project>
'@ | Set-Content -Path (Join-Path $proy "TechStore.DbFirst.csproj") -Encoding UTF8

$programFinal = @'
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
'@

# Program.cs temporal: el real usa el namespace Models, que aun no existe
# y haria fallar la compilacion que dotnet ef hace antes de generar el modelo.
'Console.WriteLine("scaffold en curso");' | Set-Content -Path (Join-Path $proy "Program.cs") -Encoding UTF8

if (-not (Get-Command dotnet-ef -ErrorAction SilentlyContinue)) {
    dotnet tool install --global dotnet-ef --version "8.*"
}

dotnet ef dbcontext scaffold $cs Microsoft.EntityFrameworkCore.SqlServer `
    --project $proy --output-dir Models --namespace TechStore.DbFirst.Models `
    --context TechStoreDbContext --no-pluralize --force

if ($LASTEXITCODE -ne 0) { throw "El scaffold fallo. Revisa el mensaje de arriba." }

$programFinal | Set-Content -Path (Join-Path $proy "Program.cs") -Encoding UTF8

dotnet run --project $proy
