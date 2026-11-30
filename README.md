# TechStore: ADO.NET vs Entity Framework Core

Práctica de Programación 2 (ITLA). Un mismo módulo de inventario y ventas implementado dos veces, con ADO.NET y con EF Core, sobre las mismas interfaces, para compararlos con mediciones propias.

## Requisitos

- Windows con Visual Studio 2022 (o `dotnet` CLI)
- .NET SDK 8 o superior
- SQL Server Express (instancia `.\SQLEXPRESS`) y SSMS o Azure Data Studio

Si tu instancia se llama distinto, cambia las dos cadenas de conexión en `src/TechStore.Consola/appsettings.json`, en `src/TechStore.Ef/TechStoreContext.cs` (la del `IDesignTimeDbContextFactory`) y en `scripts/scaffold-dbfirst.ps1`.

## Estructura

```
TechStore.sln
sql/
  TechStoreDB.sql             Crea TechStoreDB: 5 tablas, restricciones y datos (50,000 productos)
  TechStoreDB_EF_carga.sql    Carga el mismo volumen en TechStoreDB_EF
scripts/
  scaffold-dbfirst.ps1        Genera el proyecto Database First
src/
  TechStore.Core/             Entidades e interfaces (IProductoRepositorio, IVentaRepositorio)
  TechStore.Ado/              Implementación ADO.NET (Microsoft.Data.SqlClient)
  TechStore.Ef/               Implementación EF Core: Code First + migraciones
  TechStore.Consola/          Menú, demos y pruebas de rendimiento
  TechStore.DbFirst/          (se genera con el script) modelo Database First
```

## Paso a paso

### 1. Base de datos ADO.NET

Abre `sql/TechStoreDB.sql` en SSMS y ejecútalo completo. Recrea `TechStoreDB` desde cero. Al final muestra el conteo de filas (50,000 productos, 5 categorías, 100 clientes, 1,000 ventas).

La carga usa `INSERT...SELECT` con una tabla de números generada con `ROW_NUMBER()` sobre `sys.all_objects`: una sola sentencia en vez de 50,000 `INSERT` individuales.

### 2. Base de datos EF Core (Code First con migraciones)

Desde la raíz del repo:

```powershell
dotnet tool install --global dotnet-ef --version "8.*"
dotnet ef migrations add Inicial --project src/TechStore.Ef --startup-project src/TechStore.Consola
dotnet ef database update      --project src/TechStore.Ef --startup-project src/TechStore.Consola
```

Esto crea la carpeta `src/TechStore.Ef/Migrations` (haz commit de ella) y la base `TechStoreDB_EF` vacía. Luego ejecuta `sql/TechStoreDB_EF_carga.sql` en SSMS para cargar el mismo volumen de datos.

### 3. Ejecutar la aplicación

```powershell
dotnet run -c Release --project src/TechStore.Consola
```

Importante: las mediciones solo valen en **Release**. En Visual Studio usa *Ctrl+F5* con la configuración Release, o el comando de arriba.

Opciones del menú:

| Opción | Qué hace |
|---|---|
| 1 | Alterna entre ADO.NET y EF Core (la consola solo usa las interfaces) |
| 2-3 | Listar y buscar productos |
| 4 | Demo CRUD, incluido el intento de eliminar un producto con ventas (devuelve `false` con mensaje) |
| 5 | Registrar una venta |
| 6 | **Venta con ROLLBACK**: pide más stock del disponible y comprueba que no quedó nada guardado |
| 7-8 | Reporte por categoría y SQL que genera EF (`ToQueryString()`) |
| 9 | **Pruebas de rendimiento** (7 escenarios, ambas tecnologías) |
| 10 | Líneas de código de cada implementación |

Las pruebas de rendimiento imprimen el equipo (procesador, RAM, versión de SQL Server) y guardan un `resultados_rendimiento_*.csv` en la carpeta donde se ejecuta.

### 4. Database First

```powershell
powershell -ExecutionPolicy Bypass -File scripts\scaffold-dbfirst.ps1
```

Crea `src/TechStore.DbFirst`, ejecuta `Scaffold-DbContext` equivalente (`dotnet ef dbcontext scaffold`) contra `TechStoreDB` y corre una consulta de prueba. Compara el modelo generado en `src/TechStore.DbFirst/Models` con el de Code First para el informe.

## Decisiones de diseño

- **Interfaces comunes.** Se agregaron `ObtenerPrimeros(int)` y `AgregarEnBloque(List<Producto>)` para poder medir 1,000/10,000/50,000 filas y la inserción en bloque. No se quitó ni cambió ningún método original.
- **ADO.NET.** Todas las consultas usan parámetros tipados (`SqlParameter` con tipo y tamaño, sin `AddWithValue`). `Buscar` arma el `WHERE` dinámicamente y escapa los comodines de `LIKE`. El reporte es un `JOIN` + `GROUP BY`. La inserción en bloque usa `SqlBulkCopy`.
- **Venta transaccional.** En ambas tecnologías: insertar venta, verificar stock de cada producto, insertar detalle, descontar stock y calcular el total, todo en una transacción. Si falta stock se lanza `InvalidOperationException` y se hace rollback completo. En ADO.NET se lee el stock con `UPDLOCK` para que dos ventas simultáneas no descuenten el mismo stock.
- **EF Core.** Mapeo con Fluent API (restricciones `CHECK`, `UNIQUE`, `DEFAULT`, precisión decimal) para que `TechStoreDB_EF` tenga las mismas restricciones que `TechStoreDB`. `AjustarPrecios` existe en dos versiones: cargando entidades y con `ExecuteUpdate`. `ObtenerTodos`/`ObtenerPrimeros` tienen una sobrecarga para `AsNoTracking`.
- **Mediciones.** `Stopwatch`, 5 repeticiones, se descarta la primera, promedio en ms. Ambas bases tienen el mismo volumen y se usan las mismas semillas aleatorias. Los datos temporales de las pruebas de inserción (códigos `BENCH...`) se borran fuera del cronómetro.

## Parte F: métricas de desarrollo

La opción 10 del menú cuenta las líneas de cada implementación. Estos datos los debes registrar tú:

| Métrica | ADO.NET | EF Core |
|---|---|---|
| Líneas de código (opción 10) | | |
| Tiempo de desarrollo | | |
| Errores encontrados (compilación / ejecución) | | |
| Archivos modificados al agregar `Marca` | | |
| Líneas modificadas al agregar `Marca` | | |

**Prueba del cambio `Marca`** (agrega la columna `Marca NVARCHAR(50)` a `Producto`):

1. Haz un commit antes de empezar y trabaja en una rama por tecnología.
2. ADO.NET: `ALTER TABLE` en SQL, propiedad en `Producto`, y todas las consultas que leen o escriben productos (`Columnas`, `Leer`, `INSERT`, `UPDATE`, `ParametrosProducto`, `AgregarEnBloque`).
3. EF Core: propiedad en `Producto`, `HasMaxLength(50)` en el contexto, `dotnet ef migrations add AgregarMarca` y `dotnet ef database update`.
4. Mide con `git diff --stat` (archivos y líneas) y anota los resultados.
5. Revierte con `git checkout` para no alterar las mediciones.

## Capturas para la entrega

Menú, venta con rollback (opción 6), migraciones aplicadas, salida del scaffolding y la tabla de resultados de rendimiento (opción 9).
