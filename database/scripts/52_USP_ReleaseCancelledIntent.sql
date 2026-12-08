CREATE OR ALTER PROCEDURE dbo.USP_ReleaseCancelledIntent @orderId INT, @buyerId INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRY
        BEGIN TRANSACTION;
        DECLARE @payment NVARCHAR(50), @delivery NVARCHAR(50);
        SELECT @payment=PaymentStatus, @delivery=DeliveryStatus
        FROM dbo.[Order] WITH (UPDLOCK,HOLDLOCK)
        WHERE Id=@orderId AND BuyerId=@buyerId;
        IF @payment IS NULL
            THROW 50307, N'No se encontró la orden.', 1;
        IF NOT (@payment=N'Failed' AND @delivery=N'Cancelled')
            EXEC dbo.USP_RevertOrderStock @orderId=@orderId, @failureReason=N'Pago cancelado por el proveedor';
        COMMIT;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() <> 0 ROLLBACK;
        THROW;
    END CATCH;
END;
GO
