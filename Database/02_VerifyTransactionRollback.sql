USE AdoNetDataServiceDb;
GO

-- Check the stock for products affected by the successful order and rollback test.
-- Expected after the demonstrated tests: Product 1 = 38; Product 2 = 24; Product 3 = 18.
SELECT ProductId, Name, Stock
FROM dbo.Products
WHERE ProductId IN (1, 2, 3)
ORDER BY ProductId;
GO

-- The failed request used this customer name. Expected count: 0.
SELECT COUNT(*) AS RollbackTestOrderCount
FROM dbo.Orders
WHERE CustomerName = N'Rollback Test';
GO

-- No order lines for a failed Rollback Test order should exist. Expected count: 0.
SELECT COUNT(*) AS RollbackTestOrderItemCount
FROM dbo.OrderItems AS oi
INNER JOIN dbo.Orders AS o ON o.OrderId = oi.OrderId
WHERE o.CustomerName = N'Rollback Test';
GO

-- Verify the successfully committed sample order. Expected OrderId 1 and TotalAmount 3697.00.
SELECT OrderId, CustomerName, OrderDate, TotalAmount
FROM dbo.Orders
WHERE OrderId = 1;
GO

-- Display the final product catalogue after temporary test-data cleanup.
SELECT ProductId, Name, Category, Price, Stock
FROM dbo.Products
ORDER BY ProductId;
GO
