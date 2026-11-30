/* =====================================================================
   TechStoreDB_EF_carga.sql
   Carga el MISMO volumen de datos en TechStoreDB_EF.
   Orden: 1) dotnet ef database update (crea TechStoreDB_EF vacia)
          2) ejecutar este script.
   ===================================================================== */

USE TechStoreDB_EF;
GO

INSERT INTO Categoria (Nombre)
VALUES (N'Laptops'), (N'Celulares'), (N'Accesorios'), (N'Monitores'), (N'Componentes');

;WITH n AS (
    SELECT TOP (100) ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS i
    FROM sys.all_objects a CROSS JOIN sys.all_objects b
)
INSERT INTO Cliente (Cedula, Nombre, Email)
SELECT RIGHT('00000000000' + CAST(i AS VARCHAR(11)), 11),
       CONCAT(N'Cliente ', i),
       CONCAT(N'cliente', i, N'@techstore.test')
FROM n;

;WITH n AS (
    SELECT TOP (50000) ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS i
    FROM sys.all_objects a CROSS JOIN sys.all_objects b
)
INSERT INTO Producto (Codigo, Nombre, Precio, Stock, IdCategoria)
SELECT CONCAT('P', RIGHT('000000' + CAST(i AS VARCHAR(10)), 6)),
       CONCAT(CHOOSE((i % 5) + 1, N'Laptop', N'Celular', N'Accesorio', N'Monitor', N'Componente'),
              N' Modelo ', i),
       CAST(10 + ((i * 7919) % 99000) / 10.0 AS DECIMAL(10,2)),
       50 + ((i * 13) % 451),
       (SELECT MIN(IdCategoria) FROM Categoria) + (i % 5)
FROM n;

;WITH n AS (
    SELECT TOP (1000) ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS i
    FROM sys.all_objects a CROSS JOIN sys.all_objects b
)
INSERT INTO Venta (IdCliente, Fecha, Total)
SELECT (SELECT MIN(IdCliente) FROM Cliente) + ((i - 1) % 100),
       DATEADD(DAY, -(i % 365), GETDATE()),
       0
FROM n;

DECLARE @minProd INT = (SELECT MIN(IdProducto) FROM Producto);

INSERT INTO DetalleVenta (IdVenta, IdProducto, Cantidad, PrecioUnitario)
SELECT v.IdVenta, p.IdProducto, 1 + ((v.IdVenta + k.n) % 5), p.Precio
FROM Venta v
CROSS JOIN (VALUES (1), (2), (3)) AS k(n)
JOIN Producto p ON p.IdProducto = @minProd + ((v.IdVenta * 3 + k.n * 1013) % 50000);

UPDATE v
SET Total = d.Total
FROM Venta v
JOIN (SELECT IdVenta, SUM(Cantidad * PrecioUnitario) AS Total
      FROM DetalleVenta GROUP BY IdVenta) d ON d.IdVenta = v.IdVenta;
GO

SELECT 'Categoria' AS Tabla, COUNT(*) AS Filas FROM Categoria
UNION ALL SELECT 'Cliente',      COUNT(*) FROM Cliente
UNION ALL SELECT 'Producto',     COUNT(*) FROM Producto
UNION ALL SELECT 'Venta',        COUNT(*) FROM Venta
UNION ALL SELECT 'DetalleVenta', COUNT(*) FROM DetalleVenta;
GO
