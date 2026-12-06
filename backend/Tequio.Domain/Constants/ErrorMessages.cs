namespace Tequio.Domain.Constants
{
    /// <summary>
    /// Centralized catalog of localized Spanish error messages returned by the API across all domain modules.
    /// </summary>
    public static class ErrorMessages
    {
        /// <summary>Message returned when an unexpected SQL Server or persistence error occurs.</summary>
        public const string DatabaseError = "Ocurrió un error al procesar la solicitud en la base de datos.";

        /// <summary>Message returned when a requested record cannot be found.</summary>
        public const string RecordNotFound = "No se encontró el registro solicitado.";

        /// <summary>Message returned when a mandatory input field is missing or blank.</summary>
        public const string RequiredFieldMissing = "Este campo es obligatorio.";

        /// <summary>Message returned when a URL string does not conform to a valid URI format.</summary>
        public const string InvalidUrl = "El formato de la URL no es válido.";

        /// <summary>Message returned when an email address fails format validation.</summary>
        public const string InvalidEmail = "El formato del correo electrónico no es válido.";

        /// <summary>Message returned when a registering user is younger than 18 years old.</summary>
        public const string AgeRestriction = "Debes ser mayor de 18 años para registrarte.";

        /// <summary>Message returned when an email address is already associated with an account.</summary>
        public const string EmailAlreadyRegistered = "El correo electrónico ya se encuentra registrado.";

        /// <summary>Message returned when login credentials do not match any verified account.</summary>
        public const string InvalidCredentials = "El correo o la contraseña son incorrectos.";

        /// <summary>Message returned when the authenticated JWT does not contain a valid numeric user ID.</summary>
        public const string InvalidTokenUserId =
            "El token proporcionado no contiene un identificador de usuario válido.";

        /// <summary>Message returned when the configured HMAC-SHA256 JWT signing key is shorter than 32 bytes.</summary>
        public const string JwtSigningKeyTooShort = "La clave de firma JWT debe contener al menos 32 bytes.";

        /// <summary>Message returned when a user attempts to promote an account that already has the Producer role.</summary>
        public const string UserAlreadyProducer = "El usuario ya cuenta con el rol de productor.";

        /// <summary>Message returned when a target standard administrator account does not exist.</summary>
        public const string AdminNotFound = "No se encontró la cuenta de administrador especificada.";

        /// <summary>Message returned when the prospective administrator's email address is omitted.</summary>
        public const string MasterAdminEmailRequired =
            "El correo electrónico del nuevo administrador es obligatorio.";

        /// <summary>Message returned when the authenticated master administrator's email cannot be resolved.</summary>
        public const string MasterAdminEmailUnavailable =
            "No se pudo obtener el correo del administrador maestro.";

        /// <summary>Message returned when seed credentials for the master administrator are missing or invalid.</summary>
        public const string MasterAdminCredentialsNotConfigured =
            "Las credenciales del administrador maestro no están configuradas correctamente.";

        /// <summary>Message returned when an administrator account requires master admin OTP approval.</summary>
        public const string AdminProtectedAuthorizationRequired =
            "La cuenta administrativa requiere autorización protegida.";

        /// <summary>Message returned when no pending administrator authorization exists for the target email.</summary>
        public const string AdminAuthorizationNotApplicable =
            "No hay una solicitud pendiente de autorización administrativa para esta cuenta.";

        /// <summary>Message returned when a verification or recovery OTP code is missing.</summary>
        public const string OtpRequired = "El código de verificación es obligatorio.";

        /// <summary>Message returned when a submitted OTP code does not match the active code.</summary>
        public const string OtpInvalid = "El código de verificación es incorrecto.";

        /// <summary>Message returned when the submitted OTP code has passed its expiration window.</summary>
        public const string OtpExpired = "El código de verificación ha expirado. Solicita uno nuevo.";

        /// <summary>Message returned when a user requests a new OTP code before the one-minute cooldown elapses.</summary>
        public const string WaitAMinuteBeforeRequestingNewCode = "Espera un minuto antes de pedir otro código.";

        /// <summary>Message returned when the maximum number of OTP requests within 15 minutes has been reached.</summary>
        public const string CodeLimitReachedWaitForExpiration =
            "Se alcanzó el límite. Espera a que venza el periodo de quince minutos.";

        /// <summary>Message returned when the active OTP code has exhausted its validation attempts.</summary>
        public const string WaitForOutOfAttemptsCodeToExpire =
            "Espera a que venza el código actual sin intentos disponibles.";

        /// <summary>Message returned when a zero-based page index is negative.</summary>
        public const string NegativePageIndex = "El índice de página no puede ser negativo.";

        /// <summary>Message returned when a requested page size is zero or negative.</summary>
        public const string InvalidPageSize = "El tamaño de página debe ser mayor a cero.";

        /// <summary>Message returned when a product listing page size exceeds 100 items.</summary>
        public const string PageSizeExceeded = "El tamaño de página no puede exceder los 100 productos.";

        /// <summary>Message returned when a one-based page number is less than 1.</summary>
        public const string NegativePageNumber = "El número de página debe ser mayor o igual a 1.";

        /// <summary>Message returned when a page size falls outside the inclusive range of 1 to 100.</summary>
        public const string InvalidPageSizeRange = "El tamaño de página debe estar entre 1 y 100.";

        /// <summary>Message returned when an entity identifier is not a positive integer.</summary>
        public const string InvalidPositiveId = "El identificador debe ser positivo.";

        /// <summary>Composite format message indicating that parameter {0} must be greater than or equal to zero.</summary>
        public const string NumberMustBeGreaterOrEqualToZeroFormat =
            "El valor de {0} debe ser mayor o igual a cero.";

        /// <summary>Composite format message indicating that parameter {0} must be greater than or equal to one.</summary>
        public const string NumberMustBeGreaterOrEqualToOneFormat =
            "El valor de {0} debe ser mayor o igual a uno.";

        /// <summary>Composite format message indicating that the page index cannot exceed {0}.</summary>
        public const string PageIndexExceededFormat = "El índice de página no puede ser mayor a {0}.";

        /// <summary>Composite format message indicating that the page size cannot be smaller than {0}.</summary>
        public const string PageSizeBelowMinimumFormat = "El tamaño de página no puede ser menor a {0}.";

        /// <summary>Composite format message indicating that the page size cannot exceed {0}.</summary>
        public const string PageSizeAboveMaximumFormat = "El tamaño de página no puede ser mayor a {0}.";

        /// <summary>Composite format message indicating that parameter {0} is not a valid integer.</summary>
        public const string InvalidNumericValueFormat = "El valor de {0} no es un número válido.";

        /// <summary>Message returned when an uploaded image exceeds the 5 MB size limit.</summary>
        public const string FileTooLarge = "La imagen supera el límite máximo permitido de 5MB.";

        /// <summary>Message returned when a required image URL is omitted.</summary>
        public const string RequiredImageUrl = "La URL de la imagen es obligatoria.";

        /// <summary>Message returned when no valid image file is attached to an upload request.</summary>
        public const string InvalidImageFile = "No se proporcionó ninguna imagen válida.";

        /// <summary>Message returned when an uploaded image is not in JPG, PNG, or WebP format.</summary>
        public const string UnsupportedImageFormat = "Solo se admiten fotografías en formato JPG, PNG o WebP.";

        /// <summary>Message returned when the target user does not exist or lacks the Producer role.</summary>
        public const string ProducerNotFoundOrUnauthorized =
            "El usuario especificado no existe o no tiene permisos de productor.";

        /// <summary>Message returned when the specified product category identifier does not exist.</summary>
        public const string CategoryNotFound = "La categoría especificada no existe.";

        /// <summary>Message returned when a producer attempts to register a duplicate active product name.</summary>
        public const string DuplicateProductName =
            "Ya existe un producto activo con el mismo nombre para este productor.";

        /// <summary>Message returned when a product does not exist or belongs to a different producer.</summary>
        public const string ProductNotFoundOrForbidden =
            "El producto no existe o no pertenece al productor especificado.";

        /// <summary>Message returned when attempting to deactivate a product that is already inactive.</summary>
        public const string ProductAlreadyDeactivated = "El producto ya se encuentra desactivado.";

        /// <summary>Message returned when a base product cannot be deactivated due to active or confirmed batches.</summary>
        public const string ProductHasActiveBatches =
            "No se puede dar de baja el producto porque tiene lotes activos o confirmados.";

        /// <summary>Message returned when delivery point input or pagination arguments fail validation.</summary>
        public const string InvalidDeliveryPointData =
            "Los datos del punto de entrega o la paginación no son válidos.";

        /// <summary>Message returned when delivery point fields, coordinates, or municipality are invalid.</summary>
        public const string InvalidDeliveryPointFields =
            "Verifica los campos, las coordenadas y el municipio seleccionado.";

        /// <summary>Message returned when delivery point pagination parameters are outside valid bounds.</summary>
        public const string DeliveryPointInvalidPagination =
            "La página debe ser positiva y su tamaño entre 1 y 100.";

        /// <summary>Message returned when a requested physical delivery point does not exist.</summary>
        public const string DeliveryPointNotFound = "No se encontró el punto de entrega.";

        /// <summary>Message returned when a selected delivery point does not exist or is currently inactive.</summary>
        public const string DeliveryPointInactiveOrNotFound =
            "El punto de entrega seleccionado no existe o no está activo.";

        /// <summary>Message returned when a delivery point with the same name already exists in the municipality.</summary>
        public const string DeliveryPointDuplicateName =
            "Ya existe un punto con ese nombre en el municipio.";

        /// <summary>Message returned when a delivery point has active batches or is already inactive.</summary>
        public const string DeliveryPointHasActiveBatches =
            "El punto de entrega tiene lotes vigentes o no está activo.";

        /// <summary>Message returned when a delivery point cannot be deactivated due to associated batches.</summary>
        public const string DeliveryPointHasAssociatedBatches =
            "El punto tiene lotes asociados y no se puede desactivar.";

        /// <summary>Message returned when the specified municipality does not exist or mismatches the city.</summary>
        public const string InvalidMunicipality =
            "El municipio especificado no existe o no corresponde a la ciudad.";

        /// <summary>Message returned when no valid base product is selected for a batch.</summary>
        public const string MustSelectValidBaseProduct = "Debes seleccionar un producto base válido.";

        /// <summary>Message returned when a batch minimum goal is less than 1.</summary>
        public const string InvalidMinimumGoal = "La meta mínima del lote debe ser al menos 1.";

        /// <summary>Message returned when a batch closing deadline is not in the future.</summary>
        public const string InvalidBatchDeadline =
            "La fecha límite del lote debe ser posterior a la fecha actual.";

        /// <summary>Message returned when a batch does not define at least one closed package.</summary>
        public const string AtLeastOneClosedPackage = "El lote debe incluir al menos un paquete cerrado válido.";

        /// <summary>Message returned when a package lacks a valid name, content, price, or positive quantity.</summary>
        public const string PackageRequirementsNotMet =
            "Todos los paquetes deben tener nombre, contenido, precio y cantidad mayores a cero.";

        /// <summary>Message returned when two or more packages in the same batch share the same name.</summary>
        public const string DuplicatePackageNames = "Cada paquete del lote debe tener un nombre diferente.";

        /// <summary>Message returned when total package inventory is lower than the batch minimum goal.</summary>
        public const string BatchInventoryInsufficientForGoal =
            "El inventario total de los paquetes no alcanza para cubrir la meta mínima del lote.";

        /// <summary>Message returned when general batch payload validation fails.</summary>
        public const string InvalidBatchData =
            "Verifica los datos, la meta, la fecha límite y los paquetes del lote.";

        /// <summary>Message returned when the caller is not a verified producer owning the referenced active product.</summary>
        public const string BatchProducerUnauthorized =
            "Necesitas ser productor verificado y dueño de un producto activo.";

        /// <summary>Message returned when a stock reservation request contains invalid or duplicated packages.</summary>
        public const string InvalidStockReservationData =
            "Selecciona paquetes y cantidades válidos y sin duplicados.";

        /// <summary>Message returned when an unverified account attempts to reserve batch packages.</summary>
        public const string VerifiedBuyerRequired =
            "Necesitas una cuenta de comprador verificada para apartar paquetes.";

        /// <summary>Message returned when an idempotency request reference was already used for another reservation.</summary>
        public const string DuplicateReservationRequest =
            "La referencia de solicitud ya se utilizó en otro apartado.";

        /// <summary>Message returned when the targeted batch is no longer open for reservations.</summary>
        public const string BatchNotAvailable = "El lote seleccionado ya no está disponible.";

        /// <summary>Message returned when remaining package stock is insufficient for the reservation.</summary>
        public const string InsufficientBatchStock =
            "El inventario disponible no alcanza para los paquetes solicitados.";

        /// <summary>Message returned when a batch identifier is zero or negative.</summary>
        public const string InvalidBatchId = "El identificador del lote no es válido.";

        /// <summary>Message returned when a requested batch does not exist or is no longer available.</summary>
        public const string BatchNotFoundOrUnavailable = "El lote solicitado no existe o ya no está disponible.";

        /// <summary>Message returned when the batch targeted for closing evaluation cannot be found.</summary>
        public const string BatchNotFoundForClosing =
            "No se encontró el lote especificado para evaluar su cierre.";

        /// <summary>Message returned when a batch listing page size exceeds 100 items.</summary>
        public const string BatchPageSizeExceeded = "El tamaño de página no puede exceder los 100 lotes.";

        /// <summary>Message returned when a batch does not exist or does not belong to the requesting producer.</summary>
        public const string BatchNotFoundOrForbidden =
            "El lote no existe o no pertenece al productor especificado.";

        /// <summary>Message returned when attempting to cancel a batch that is no longer active.</summary>
        public const string BatchCannotBeCancelled = "Solo se pueden cancelar lotes que se encuentren activos.";

        /// <summary>Message returned when a batch cannot be cancelled because it has paid or confirmed orders.</summary>
        public const string BatchHasPaidOrders =
            "No se puede cancelar el lote porque ya cuenta con órdenes pagadas o confirmadas.";

        /// <summary>Message returned when attempting to edit an inactive or expired batch.</summary>
        public const string BatchNotEditable =
            "Solo se pueden editar lotes activos cuya fecha límite aún no haya vencido.";

        /// <summary>Message returned when base product or delivery point changes are blocked due to existing orders.</summary>
        public const string BatchCoreFieldsLockedWithOrders =
            "No se puede cambiar el producto base ni el punto de entrega porque el lote ya tiene pedidos " +
            "registrados.";

        /// <summary>Message returned when one or more package identifiers are invalid, duplicated, or outside the batch.</summary>
        public const string InvalidBatchPackageId =
            "Uno o más identificadores de paquete no son válidos, están duplicados o no pertenecen al lote.";

        /// <summary>Message returned when attempting to delete or lower price/stock of packages with existing orders.</summary>
        public const string BatchPackageLockedWithOrders =
            "No se pueden eliminar ni reducir el stock o precio de paquetes que ya tienen pedidos asociados.";

        /// <summary>Message returned when updated available stock plus sold units fails to cover the batch minimum goal.</summary>
        public const string BatchUpdateInventoryInsufficientForGoal =
            "El inventario disponible más las unidades vendidas debe ser al menos 1 y cubrir la meta mínima " +
            "del lote.";

        /// <summary>Message returned when checkout payload validation fails for buyer, batch, or package quantities.</summary>
        public const string InvalidOrderData =
            "Verifica el comprador, el lote y las cantidades de los paquetes.";

        /// <summary>Message returned when the authenticated buyer account cannot be found.</summary>
        public const string BuyerNotFound = "Tu cuenta de comprador no se encuentra registrada.";

        /// <summary>Message returned when the buyer identifier is missing during order creation.</summary>
        public const string OrderBuyerIdRequired =
            "No se pudo identificar al comprador para registrar la orden.";

        /// <summary>Message returned when the buyer identifier is missing during order history retrieval.</summary>
        public const string OrderHistoryBuyerIdRequired =
            "No se pudo identificar al comprador para consultar sus órdenes.";

        /// <summary>Message returned when an order does not reference a valid batch and at least one package.</summary>
        public const string OrderBatchAndPackagesRequired =
            "Debes seleccionar un lote válido y al menos un paquete.";

        /// <summary>Message returned when the batch targeted by an order is missing, expired, or unavailable.</summary>
        public const string OrderBatchNotAvailable =
            "El lote seleccionado no existe, ya venció o no está disponible.";

        /// <summary>Message returned when requested packages do not belong to the specified batch.</summary>
        public const string OrderPackagesNotInBatch =
            "Uno o más paquetes seleccionados no pertenecen a este lote.";

        /// <summary>Message returned when available package stock cannot satisfy the requested order quantities.</summary>
        public const string InsufficientOrderStock =
            "No hay inventario suficiente para las cantidades elegidas.";

        /// <summary>Message returned when an order identifier is zero or negative.</summary>
        public const string InvalidOrderId = "El identificador de la orden no es válido.";

        /// <summary>Message returned when the requested order cannot be found.</summary>
        public const string OrderNotFound = "No se encontró la orden solicitada.";

        /// <summary>Message returned when stock reversion is attempted on an already reverted order.</summary>
        public const string OrderStockAlreadyReverted =
            "El inventario de esta orden ya fue revertido anteriormente.";

        /// <summary>Message returned when stock reversion is attempted on an order that is not pending.</summary>
        public const string OrderNotPendingForReversion =
            "Solo se puede revertir el inventario de órdenes pendientes.";

        /// <summary>Message returned when physical delivery is attempted for an order without confirmed payment.</summary>
        public const string OrderPaymentNotConfirmed =
            "La orden asociada aún no cuenta con un pago confirmado.";

        /// <summary>Message returned when payment initialization fails and reserved stock has been released.</summary>
        public const string OrderPaymentFailed =
            "No se pudo procesar tu pago en este momento. El inventario reservado fue liberado.";

        /// <summary>Message returned when the payment gateway rejects or cancels the payment intent.</summary>
        public const string OrderPaymentRejectedByGateway =
            "El pago fue rechazado o cancelado por la pasarela de pagos.";

        /// <summary>Message returned when payment is rejected and reserved inventory has been restored.</summary>
        public const string OrderPaymentRejected =
            "Tu pago fue rechazado. El inventario reservado se devolvió correctamente.";

        /// <summary>Message returned when delivery code or producer identifier is invalid during delivery validation.</summary>
        public const string InvalidDeliveryValidationData =
            "Ingresa un código de entrega y productor válidos.";

        /// <summary>Message returned when the authenticated producer identifier is missing during delivery validation.</summary>
        public const string DeliveryProducerIdRequired = "No se pudo identificar al productor autenticado.";

        /// <summary>Message returned when a submitted delivery code is blank or malformed.</summary>
        public const string InvalidDeliveryCode = "Ingresa un código de entrega válido.";

        /// <summary>Message returned when no order matches the submitted delivery code.</summary>
        public const string DeliveryCodeNotFound = "El código de entrega no existe o es incorrecto.";

        /// <summary>Message returned when a producer attempts to validate delivery for another producer's batch.</summary>
        public const string DeliveryProducerUnauthorized =
            "No tienes permiso para validar la entrega de este lote.";

        /// <summary>Message returned when a buyer's delivery code has already been redeemed.</summary>
        public const string DeliveryCodeAlreadyUsed = "Este código de entrega ya fue utilizado anteriormente.";

        /// <summary>Message returned when a payment amount is zero or negative.</summary>
        public const string PaymentAmountMustBePositive = "El monto del pago debe ser mayor a cero.";

        /// <summary>Message returned when a payment amount is below Stripe's minimum chargeable threshold.</summary>
        public const string PaymentAmountTooSmall = "El monto del pago es demasiado pequeño para procesarse.";

        /// <summary>Message returned when a Stripe PaymentIntent identifier is missing.</summary>
        public const string PaymentIntentIdRequired = "El identificador del intento de pago es obligatorio.";

        /// <summary>Message returned when Stripe indicates the PaymentIntent still requires a payment method.</summary>
        public const string PaymentRequiresMethod =
            "El pago no pudo completarse. Intenta nuevamente con otro método de pago.";

        /// <summary>Message returned when Stripe requires additional bank authentication (such as 3D Secure).</summary>
        public const string PaymentRequiresAction =
            "El pago requiere una verificación adicional de tu banco para completarse.";

        /// <summary>Message returned when Stripe reports the PaymentIntent is still processing asynchronously.</summary>
        public const string PaymentStillProcessing =
            "El pago sigue en proceso. Espera unos momentos y verifica nuevamente.";

        /// <summary>Message returned when the Stripe PaymentIntent was canceled before completion.</summary>
        public const string PaymentIntentCanceled = "El intento de pago fue cancelado antes de completarse.";

        /// <summary>Message returned when Stripe has not yet confirmed the payment as succeeded.</summary>
        public const string PaymentNotConfirmed = "El pago aún no ha sido confirmado. Intenta nuevamente.";

        /// <summary>Message returned when communication with the Stripe gateway fails unexpectedly.</summary>
        public const string PaymentProcessingUnavailable =
            "No fue posible procesar el pago en este momento. Intenta nuevamente más tarde.";

        /// <summary>Message returned when the card issuer declines the transaction.</summary>
        public const string PaymentCardDeclined =
            "Tu tarjeta fue rechazada. Verifica los datos o intenta con otro método de pago.";

        /// <summary>Message returned when the payment card lacks sufficient funds.</summary>
        public const string PaymentInsufficientFunds =
            "La tarjeta no cuenta con fondos suficientes para completar el pago.";

        /// <summary>Message returned when the provided payment card has expired.</summary>
        public const string PaymentExpiredCard = "La tarjeta ingresada está vencida. Intenta con otra tarjeta.";

        /// <summary>Message returned when the provided card security code (CVC) is invalid.</summary>
        public const string PaymentIncorrectCvc = "El código de seguridad de la tarjeta es incorrecto.";

        /// <summary>Message returned when the referenced payment record cannot be found in Stripe or storage.</summary>
        public const string PaymentRecordNotFound = "No se encontró el registro de pago solicitado.";

        /// <summary>Message returned when SMTP delivery fails without exposing provider internals.</summary>
        public const string EmailDeliveryFailed = "No fue posible enviar el correo en este momento.";

        /// <summary>Message returned when an outbound email recipient address is invalid.</summary>
        public const string InvalidRecipientEmail = "El correo electrónico del destinatario no es válido.";

        /// <summary>Message returned when a generated or provided security code is not exactly six digits.</summary>
        public const string InvalidSecurityCodeFormat = "El código de seguridad debe tener 6 dígitos.";

        /// <summary>Message returned when an unsupported security email template type is requested.</summary>
        public const string InvalidEmailType = "El tipo de correo no es válido.";

        /// <summary>Message returned when the security code expiration period is not greater than zero.</summary>
        public const string InvalidSecurityCodeExpiration = "La vigencia del código debe ser mayor que cero.";

        /// <summary>Message returned when an order receipt email lacks an order folio.</summary>
        public const string OrderFolioRequired = "El folio de la orden es obligatorio.";

        /// <summary>Message returned when an order receipt email lacks a physical delivery code.</summary>
        public const string DeliveryCodeRequired = "El código de entrega es obligatorio.";

        /// <summary>Message returned when an order receipt email contains no purchased packages.</summary>
        public const string OrderReceiptPackagesRequired =
            "El comprobante debe incluir al menos un paquete comprado.";

        /// <summary>Message returned when an order receipt total amount is zero or negative.</summary>
        public const string OrderTotalAmountMustBePositive =
            "El monto total de la orden debe ser mayor que cero.";

        /// <summary>Message returned when a producer identifier for metrics queries is invalid.</summary>
        public const string InvalidMetricsProducerId = "El identificador del productor no es válido.";

        /// <summary>Message returned when a metrics or report start date is later than its end date.</summary>
        public const string InvalidMetricsDateRange =
            "La fecha inicial no puede ser posterior a la fecha final.";

        /// <summary>Message returned when a category filter identifier for admin metrics is invalid.</summary>
        public const string InvalidMetricsCategoryId = "El identificador de la categoría no es válido.";

        /// <summary>Message returned when a non-admin manifest query omits the producer identifier.</summary>
        public const string ManifestProducerIdRequired =
            "El identificador del productor es obligatorio para consultar el manifiesto.";

        /// <summary>Message returned when the batch requested for a delivery manifest does not exist.</summary>
        public const string ManifestBatchNotFound = "El lote solicitado no existe.";

        /// <summary>Message returned when a producer requests the delivery manifest of another producer's batch.</summary>
        public const string ManifestAccessForbidden =
            "No tienes permiso para consultar el manifiesto de un lote que no te pertenece.";

        /// <summary>Message returned when a producer attempts to reserve packages from their own batch.</summary>
        public const string OrderOwnBatchNotAllowed = "No puedes apartar paquetes de tu propio lote.";

        /// <summary>Message returned when order payment confirmation omits the Stripe PaymentIntent ID.</summary>
        public const string OrderPaymentIntentRequired = "El identificador de pago de Stripe es obligatorio.";

        /// <summary>Message returned when attempting to confirm payment for an already canceled or rejected order.</summary>
        public const string OrderAlreadyCanceledOrRejected =
            "La orden ya fue cancelada o rechazada y no puede confirmarse.";
    }
}