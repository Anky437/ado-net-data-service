/* Run this script in SQL Server Management Studio (SSMS) or Azure Data Studio. */

IF DB_ID(N'AdoNetDataServiceDb') IS NULL
BEGIN
    CREATE DATABASE AdoNetDataServiceDb;
END;
GO

USE AdoNetDataServiceDb;
GO

IF OBJECT_ID(N'dbo.Products', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Products
    (
        ProductId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Products PRIMARY KEY,
        Name NVARCHAR(100) NOT NULL,
        Category NVARCHAR(60) NOT NULL,
        Price DECIMAL(10,2) NOT NULL,
        Stock INT NOT NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_Products_CreatedAt DEFAULT SYSUTCDATETIME(),
        CONSTRAINT CK_Products_Price CHECK (Price > 0),
        CONSTRAINT CK_Products_Stock CHECK (Stock >= 0)
    );
END;
GO

IF OBJECT_ID(N'dbo.Orders', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Orders
    (
        OrderId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Orders PRIMARY KEY,
        CustomerName NVARCHAR(100) NOT NULL,
        OrderDate DATETIME2 NOT NULL CONSTRAINT DF_Orders_OrderDate DEFAULT SYSUTCDATETIME(),
        TotalAmount DECIMAL(12,2) NOT NULL CONSTRAINT DF_Orders_TotalAmount DEFAULT (0),
        CONSTRAINT CK_Orders_TotalAmount CHECK (TotalAmount >= 0)
    );
END;
GO

IF OBJECT_ID(N'dbo.OrderItems', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.OrderItems
    (
        OrderItemId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_OrderItems PRIMARY KEY,
        OrderId INT NOT NULL,
        ProductId INT NOT NULL,
        Quantity INT NOT NULL,
        UnitPrice DECIMAL(10,2) NOT NULL,
        CONSTRAINT FK_OrderItems_Orders FOREIGN KEY (OrderId)
            REFERENCES dbo.Orders(OrderId),
        CONSTRAINT FK_OrderItems_Products FOREIGN KEY (ProductId)
            REFERENCES dbo.Products(ProductId),
        CONSTRAINT CK_OrderItems_Quantity CHECK (Quantity > 0),
        CONSTRAINT CK_OrderItems_UnitPrice CHECK (UnitPrice > 0)
    );
END;
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Products)
BEGIN
    INSERT INTO dbo.Products (Name, Category, Price, Stock)
    VALUES
        (N'Wireless Mouse', N'Accessories', 599.00, 40),
        (N'Mechanical Keyboard', N'Accessories', 2499.00, 25),
        (N'USB-C Hub', N'Accessories', 1799.00, 18),
        (N'Laptop Stand', N'Office', 999.00, 30),
        (N'27-inch Monitor', N'Displays', 14999.00, 12),
        (N'Webcam', N'Accessories', 3299.00, 16),
        (N'Headphones', N'Audio', 2199.00, 22),
        (N'External SSD 1TB', N'Storage', 6499.00, 10);
END;
GO

SELECT ProductId, Name, Category, Price, Stock, CreatedAt
FROM dbo.Products
ORDER BY ProductId;
GO
