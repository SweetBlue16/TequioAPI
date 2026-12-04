namespace Tequio.Domain.Constants
{
    /// <summary>
    /// Centralized catalog for application error messages returned to the frontend.
    /// </summary>
    public static class ErrorMessages
    {
        public const string AgeRestriction = "Debes ser mayor de 18 años para registrarte.";
        public const string EmailAlreadyRegistered = "El correo electrónico ya se encuentra registrado.";
        public const string InvalidCredentials = "El correo o la contraseña son incorrectos.";
        public const string OtpExpired = "El código de verificación ha expirado. Solicita uno nuevo.";
        public const string OtpInvalid = "El código de verificación es incorrecto.";
        public const string DatabaseError = "Ocurrió un error al procesar la solicitud en la base de datos.";
        public const string FileTooLarge = "La imagen supera el límite máximo permitido de 5MB.";
        public const string InvalidUrl = "El formato de la URL no es válido.";
        public const string RequiredFieldMissing = "Este campo es obligatorio.";
        public const string RequiredImageUrl = "La URL de la imagen es obligatoria.";
        public const string RecordNotFound = "No se encontró el registro solicitado.";
        public const string MasterAdminEmailRequired = "El correo electrónico del nuevo administrador es obligatorio.";
        public const string OtpRequired = "El código de verificación es obligatorio.";
        public const string InvalidEmail = "El formato del correo electrónico no es válido.";
        public const string AdminProtectedAuthorizationRequired = "La cuenta administrativa requiere autorización protegida.";
        public const string AdminAuthorizationNotApplicable = "No hay una solicitud pendiente de autorización administrativa para esta cuenta.";

        public const string WaitAMinuteBeforeRequestingNewCode = "Espera un minuto antes de pedir otro código.";
        public const string CodeLimitReachedWaitForExpiration = "Se alcanzó el límite. Espera a que venza el periodo de quince minutos.";
        public const string WaitForOutOfAttemptsCodeToExpire = "Espera a que venza el código actual sin intentos disponibles.";

        public const string NegativePageIndex = "El índice de página no puede ser negativo.";
        public const string InvalidPageSize = "El tamaño de página debe ser mayor a cero.";
        public const string PageSizeExceeded = "El tamaño de página no puede exceder los 100 productos.";
        public const string NegativePageNumber = "El número de página debe ser mayor o igual a 1.";
        public const string InvalidPageSizeRange = "El tamaño de página debe estar entre 1 y 100.";

        public const string ProducerNotFoundOrUnauthorized = "El usuario especificado no existe o no tiene permisos de productor.";
        public const string CategoryNotFound = "La categoría especificada no existe.";
        public const string DuplicateProductName = "Ya existe un producto activo con el mismo nombre para este productor.";

        public const string ProductNotFoundOrForbidden = "El producto no existe o no pertenece al productor especificado.";
        public const string ProductAlreadyDeactivated = "El producto ya se encuentra desactivado.";
        public const string ProductHasActiveBatches = "No se puede dar de baja el producto porque tiene lotes activos o confirmados.";

        public const string MustSelectValidBaseProduct = "Debes seleccionar un producto base válido.";
        public const string InvalidMinimumGoal = "La meta mínima del lote debe ser al menos 1.";
        public const string InvalidBatchDeadline = "La fecha límite del lote debe ser posterior a la fecha actual.";
        public const string AtLeastOneClosedPackage = "El lote debe incluir al menos un paquete cerrado válido.";
        public const string PackageRequirementsNotMet = "Todos los paquetes deben tener nombre, contenido, precio y cantidad mayores a cero.";
        public const string DuplicatePackageNames = "Cada paquete del lote debe tener un nombre diferente.";
        public const string BatchInventoryInsufficientForGoal = "El inventario total de los paquetes no alcanza para cubrir la meta mínima del lote.";

        public const string UserAlreadyProducer = "El usuario ya cuenta con el rol de productor.";

        public const string InvalidDeliveryPointData = "Los datos del punto de entrega o la paginación no son válidos.";
        public const string DeliveryPointHasActiveBatches = "El punto de entrega tiene lotes vigentes o no está activo.";
        public const string DeliveryPointNotFound = "No se encontró el punto de entrega.";
        public const string InvalidMunicipality = "El municipio especificado no existe o no corresponde a la ciudad.";

        public const string InvalidBatchData = "Verifica los datos, la meta, la fecha límite y los paquetes del lote.";
        public const string BatchProducerUnauthorized = "Necesitas ser productor verificado y dueño de un producto activo.";
        public const string DeliveryPointInactiveOrNotFound = "El punto de entrega seleccionado no existe o no está activo.";
        public const string InvalidStockReservationData = "Selecciona paquetes y cantidades válidos y sin duplicados.";
        public const string VerifiedBuyerRequired = "Necesitas una cuenta de comprador verificada para apartar paquetes.";
        public const string DuplicateReservationRequest = "La referencia de solicitud ya se utilizó en otro apartado.";
        public const string BatchNotAvailable = "El lote seleccionado ya no está disponible.";
        public const string InsufficientBatchStock = "El inventario disponible no alcanza para los paquetes solicitados.";
        public const string InvalidBatchId = "El identificador del lote no es válido.";
        public const string BatchNotFoundOrUnavailable = "El lote solicitado no existe o ya no está disponible.";
        public const string BatchNotFoundForClosing = "No se encontró el lote especificado para evaluar su cierre.";
        public const string BatchPageSizeExceeded = "El tamaño de página no puede exceder los 100 lotes.";
        public const string BatchNotFoundOrForbidden = "El lote no existe o no pertenece al productor especificado.";
        public const string BatchCannotBeCancelled = "Solo se pueden cancelar lotes que se encuentren activos.";
        public const string BatchHasPaidOrders = "No se puede cancelar el lote porque ya cuenta con órdenes pagadas o confirmadas.";
        public const string BatchNotEditable = "Solo se pueden editar lotes activos cuya fecha límite aún no haya vencido.";
        public const string BatchCoreFieldsLockedWithOrders = "No se puede cambiar el producto base ni el punto de entrega porque el lote ya tiene pedidos registrados.";
        public const string InvalidBatchPackageId = "Uno o más identificadores de paquete no son válidos, están duplicados o no pertenecen al lote.";
        public const string BatchPackageLockedWithOrders = "No se pueden eliminar ni reducir el stock o precio de paquetes que ya tienen pedidos asociados.";
        public const string BatchUpdateInventoryInsufficientForGoal = "El inventario disponible más las unidades vendidas debe ser al menos 1 y cubrir la meta mínima del lote.";
        public const string AdminNotFound = "No se encontró la cuenta de administrador especificada.";

        public const string InvalidOrderData = "Verifica el comprador, el lote y las cantidades de los paquetes.";
        public const string BuyerNotFound = "Tu cuenta de comprador no se encuentra registrada.";
        public const string OrderBatchNotAvailable = "El lote seleccionado no existe, ya venció o no está disponible.";
        public const string OrderPackagesNotInBatch = "Uno o más paquetes seleccionados no pertenecen a este lote.";
        public const string InsufficientOrderStock = "No hay inventario suficiente para las cantidades elegidas.";
        public const string InvalidOrderId = "El identificador de la orden no es válido.";
        public const string OrderNotFound = "No se encontró la orden solicitada.";
        public const string OrderStockAlreadyReverted = "El inventario de esta orden ya fue revertido anteriormente.";
        public const string OrderNotPendingForReversion = "Solo se puede revertir el inventario de órdenes pendientes.";
        public const string InvalidDeliveryValidationData = "Ingresa un código de entrega y productor válidos.";
        public const string DeliveryCodeNotFound = "El código de entrega no existe o es incorrecto.";
        public const string DeliveryProducerUnauthorized = "No tienes permiso para validar la entrega de este lote.";
        public const string DeliveryCodeAlreadyUsed = "Este código de entrega ya fue utilizado anteriormente.";
        public const string OrderPaymentNotConfirmed = "La orden asociada aún no cuenta con un pago confirmado.";

        public const string InvalidMetricsProducerId = "El identificador del productor no es válido.";
        public const string InvalidMetricsDateRange = "La fecha inicial no puede ser posterior a la fecha final.";
        public const string InvalidMetricsCategoryId = "El identificador de la categoría no es válido.";
        public const string ManifestProducerIdRequired = "El identificador del productor es obligatorio para consultar el manifiesto.";
        public const string ManifestBatchNotFound = "El lote solicitado no existe.";
        public const string ManifestAccessForbidden = "No tienes permiso para consultar el manifiesto de un lote que no te pertenece.";
    }
}