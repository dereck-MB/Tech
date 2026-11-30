/* =====================================================================
   TechStoreDB.sql
   Crea la base de datos TechStoreDB con 5 tablas, restricciones y datos
   de prueba: 5 categorias, 100 clientes, 50,000 productos, 1,000 ventas.
   Ejecutar completo en SSMS / Azure Data Studio (usa lotes con GO).
   ===================================================================== */

USE master;
GO

IF DB_ID('TechStoreDB') IS NOT NULL
BEGIN
    ALTER DATABASE TechStoreDB SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
    DROP DATABASE TechStoreDB;
END
GO

CREATE DATABASE TechStoreDB;
GO

USE TechStoreDB;
GO

/* ---------------------------- TABLAS ------------------------------- */

CREATE TABLE Categoria (
    IdCategoria INT IDENTITY(1,1) NOT NULL,
    Nombre      NVARCHAR(60) NOT NULL,
    CONSTRAINT PK_Categoria        PRIMARY KEY (IdCategoria),
    CONSTRAINT UQ_Categoria_Nombre UNIQUE (Nombre)
);

CREATE TABLE Cliente (
    IdCliente INT IDENTITY(1,1) NOT NULL,
    Cedula    NVARCHAR(11)  NOT NULL,
    Nombre    NVARCHAR(100) NOT NULL,
    Email     NVARCHAR(100) NOT NULL,
    CONSTRAINT PK_Cliente        PRIMARY KEY (IdCliente),
    CONSTRAINT UQ_Cliente_Cedula UNIQUE (Cedula),
    CONSTRAINT UQ_Cliente_Email  UNIQUE (Email)
);

CREATE TABLE Producto (
    IdProducto  INT IDENTITY(1,1) NOT NULL,
    Codigo      NVARCHAR(20)  NOT NULL,
    Nombre      NVARCHAR(120) NOT NULL,
    Precio      DECIMAL(10,2) NOT NULL,
    Stock       INT           NOT NULL,
    IdCategoria INT           NOT NULL,
    CONSTRAINT PK_Producto        PRIMARY KEY (IdProducto),
    CONSTRAINT UQ_Producto_Codigo UNIQUE (Codigo),
    CONSTRAINT CK_Producto_Precio CHECK (Precio > 0),
    CONSTRAINT CK_Producto_Stock  CHECK (Stock >= 0),
    CONSTRAINT FK_Producto_Categoria FOREIGN KEY (IdCategoria)
        REFERENCES Categoria (IdCategoria)
);

CREATE INDEX IX_Producto_IdCategoria ON Producto (IdCategoria);

CREATE TABLE Venta (
    IdVenta   INT IDENTITY(1,1) NOT NULL,
    IdCliente INT           NOT NULL,
    Fecha     DATETIME2     NOT NULL CONSTRAINT DF_Venta_Fecha DEFAULT (GETDATE()),
    Total     DECIMAL(12,2) NOT NULL CONSTRAINT DF_Venta_Total DEFAULT (0),
    CONSTRAINT PK_Venta PRIMARY KEY (IdVenta),
    CONSTRAINT FK_Venta_Cliente FOREIGN KEY (IdCliente)
        REFERENCES Cliente (IdCliente)
);

CREATE INDEX IX_Venta_Fecha ON Venta (Fecha);

CREATE TABLE DetalleVenta (
    IdDetalle      INT IDENTITY(1,1) NOT NULL,
    IdVenta        INT           NOT NULL,
    IdProducto     INT           NOT NULL,
    Cantidad       INT           NOT NULL,
    PrecioUnitario DECIMAL(10,2) NOT NULL,
    CONSTRAINT PK_DetalleVenta PRIMARY KEY (IdDetalle),
    CONSTRAINT CK_DetalleVenta_Cantidad CHECK (Cantidad > 0),
    CONSTRAINT FK_DetalleVenta_Venta FOREIGN KEY (IdVenta)
        REFERENCES Venta (IdVenta),
    CONSTRAINT FK_DetalleVenta_Producto FOREIGN KEY (IdProducto)
        REFERENCES Producto (IdProducto)
);

CREATE INDEX IX_DetalleVenta_IdVenta    ON DetalleVenta (IdVenta);
CREATE INDEX IX_DetalleVenta_IdProducto ON DetalleVenta (IdProducto);
GO

/* ------------------------- CARGA DE DATOS --------------------------
   Todo se genera por conjuntos (INSERT...SELECT) con una tabla de
   numeros hecha con ROW_NUMBER() sobre sys.all_objects x sys.all_objects.
   Un WHILE con 50,000 INSERT individuales hace 50,000 viajes al motor
   y 50,000 commits; aqui es una sola sentencia. */

-- BEGIN CARGA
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
-- END CARGA
GO

/* --------------------------- VERIFICACION -------------------------- */
SELECT 'Categoria' AS Tabla, COUNT(*) AS Filas FROM Categoria
UNION ALL SELECT 'Cliente',      COUNT(*) FROM Cliente
UNION ALL SELECT 'Producto',     COUNT(*) FROM Producto
UNION ALL SELECT 'Venta',        COUNT(*) FROM Venta
UNION ALL SELECT 'DetalleVenta', COUNT(*) FROM DetalleVenta;
GO
