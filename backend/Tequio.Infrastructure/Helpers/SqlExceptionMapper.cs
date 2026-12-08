using Microsoft.Data.SqlClient;
using Tequio.Domain.Constants;
using Tequio.Domain.Services;

namespace Tequio.Infrastructure.Helpers
{
    /// <summary>
    /// Utility class to map SQL Server error numbers to Domain exceptions.
    /// </summary>
    public static class SqlExceptionMapper
    {
        /// <summary>
        /// Maps a SQL Server exception number to its corresponding domain or application exception.
        /// </summary>
        /// <param name="exception">The SQL exception thrown by the database provider.</param>
        /// <returns>A mapped exception with a user-facing Spanish error message.</returns>
        public static Exception Map(SqlException exception)
        {
            return exception.Number switch
            {
                50001 => new ArgumentException(ErrorMessages.AgeRestriction),
                50002 => new ArgumentException(ErrorMessages.EmailAlreadyRegistered),
                50003 => new ArgumentException(ErrorMessages.OtpInvalid),
                50004 => new ArgumentException(ErrorMessages.OtpExpired),
                50026 => new VerificationAttemptsExhaustedException(ErrorMessages.OtpInvalid),
                50005 => new ArgumentException(ErrorMessages.OtpInvalid),
                50006 => new ArgumentException(ErrorMessages.NegativePageIndex),
                50007 => new ArgumentException(ErrorMessages.InvalidPageSize),
                50008 => new ArgumentException(ErrorMessages.PageSizeExceeded),
                50009 => new ArgumentException(ErrorMessages.NegativePageIndex),
                50010 => new ArgumentException(ErrorMessages.InvalidPageSize),
                50011 => new ArgumentException(ErrorMessages.PageSizeExceeded),
                50012 => new ArgumentException(ErrorMessages.ProducerNotFoundOrUnauthorized),
                50013 => new ArgumentException(ErrorMessages.CategoryNotFound),
                50014 => new ArgumentException(ErrorMessages.DuplicateProductName),
                50015 => new ProductOwnershipException(ErrorMessages.ProductNotFoundOrForbidden),
                50016 => new ProductConflictException(ErrorMessages.ProductAlreadyDeactivated),
                50017 => new ProductConflictException(ErrorMessages.ProductHasActiveBatches),
                50018 => new ArgumentException(ErrorMessages.RecordNotFound),
                50019 => new ArgumentException(ErrorMessages.UserAlreadyProducer),
                50020 => new VerificationCodeRateLimitException(ErrorMessages.WaitAMinuteBeforeRequestingNewCode, 60),
                50021 => new VerificationCodeRateLimitException(ErrorMessages.CodeLimitReachedWaitForExpiration, 900),
                50022 => new VerificationCodeRateLimitException(ErrorMessages.WaitForOutOfAttemptsCodeToExpire, 900),
                50023 => new ArgumentException(ErrorMessages.AdminProtectedAuthorizationRequired),
                50024 => new ArgumentException(ErrorMessages.AdminAuthorizationNotApplicable),
                50025 => new KeyNotFoundException(ErrorMessages.AdminNotFound),
                50101 => new ArgumentException(ErrorMessages.InvalidDeliveryPointData),
                50103 => new InvalidOperationException(ErrorMessages.DeliveryPointHasActiveBatches),
                50104 => new KeyNotFoundException(ErrorMessages.DeliveryPointNotFound),
                50105 => new ArgumentException(ErrorMessages.InvalidMunicipality),
                50201 => new ArgumentException(ErrorMessages.InvalidBatchData),
                50202 => new UnauthorizedAccessException(ErrorMessages.BatchProducerUnauthorized),
                50203 => new ArgumentException(ErrorMessages.DeliveryPointInactiveOrNotFound),
                50204 => new ArgumentException(ErrorMessages.InvalidStockReservationData),
                50205 => new UnauthorizedAccessException(ErrorMessages.VerifiedBuyerRequired),
                50206 => new InvalidOperationException(ErrorMessages.DuplicateReservationRequest),
                50207 => new InvalidOperationException(ErrorMessages.BatchNotAvailable),
                50208 => new InvalidOperationException(ErrorMessages.InsufficientBatchStock),
                50210 => new ArgumentException(ErrorMessages.InvalidBatchId),
                50211 => new KeyNotFoundException(ErrorMessages.BatchNotFoundOrUnavailable),
                50212 => new KeyNotFoundException(ErrorMessages.BatchNotFoundForClosing),
                50213 => new ArgumentException(ErrorMessages.NegativePageIndex),
                50214 => new ArgumentException(ErrorMessages.InvalidPageSize),
                50215 => new ArgumentException(ErrorMessages.BatchPageSizeExceeded),
                50216 => new KeyNotFoundException(ErrorMessages.BatchNotFoundOrForbidden),
                50217 => new InvalidOperationException(ErrorMessages.BatchCannotBeCancelled),
                50218 => new InvalidOperationException(ErrorMessages.BatchHasPaidOrders),
                50219 => new InvalidOperationException(ErrorMessages.BatchNotEditable),
                50220 => new InvalidOperationException(ErrorMessages.BatchCoreFieldsLockedWithOrders),
                50221 => new ArgumentException(ErrorMessages.InvalidBatchPackageId),
                50222 => new InvalidOperationException(ErrorMessages.BatchPackageLockedWithOrders),
                50223 => new ArgumentException(ErrorMessages.BatchUpdateInventoryInsufficientForGoal),
                50301 => new ArgumentException(ErrorMessages.InvalidOrderData),
                50302 => new KeyNotFoundException(ErrorMessages.BuyerNotFound),
                50303 => new OrderConflictException(ErrorMessages.OrderBatchNotAvailable),
                50304 => new ArgumentException(ErrorMessages.OrderPackagesNotInBatch),
                50305 => new OrderConflictException(ErrorMessages.InsufficientOrderStock),
                50306 => new ArgumentException(ErrorMessages.InvalidOrderId),
                50307 => new KeyNotFoundException(ErrorMessages.OrderNotFound),
                50308 => new OrderConflictException(ErrorMessages.OrderStockAlreadyReverted),
                50309 => new OrderConflictException(ErrorMessages.OrderNotPendingForReversion),
                50310 => new ArgumentException(ErrorMessages.InvalidDeliveryValidationData),
                50311 => new KeyNotFoundException(ErrorMessages.DeliveryCodeNotFound),
                50312 => new DeliveryOwnershipException(ErrorMessages.DeliveryProducerUnauthorized),
                50313 => new OrderConflictException(ErrorMessages.DeliveryCodeAlreadyUsed),
                50314 => new OrderConflictException(ErrorMessages.OrderPaymentNotConfirmed),
                50315 => new ArgumentException(ErrorMessages.InvalidOrderData),
                50316 => new OrderConflictException(ErrorMessages.OrderOwnBatchNotAllowed),
                50317 => new ArgumentException(ErrorMessages.OrderPaymentIntentRequired),
                50318 => new KeyNotFoundException(ErrorMessages.OrderNotFound),
                50319 => new UnauthorizedAccessException(ErrorMessages.DeliveryProducerUnauthorized),
                50320 => new OrderConflictException(ErrorMessages.OrderAlreadyCanceledOrRejected),
                50701 => new ArgumentException(ErrorMessages.InvalidMetricsProducerId),
                50702 => new ArgumentException(ErrorMessages.InvalidMetricsDateRange),
                50703 => new ArgumentException(ErrorMessages.InvalidMetricsCategoryId),
                50704 => new ArgumentException(ErrorMessages.InvalidBatchId),
                50705 => new ArgumentException(ErrorMessages.ManifestProducerIdRequired),
                50706 => new KeyNotFoundException(ErrorMessages.ManifestBatchNotFound),
                50707 => new ReportAccessForbiddenException(ErrorMessages.ManifestAccessForbidden),
                _ => new InvalidOperationException(ErrorMessages.DatabaseError)
            };
        }
    }
}
