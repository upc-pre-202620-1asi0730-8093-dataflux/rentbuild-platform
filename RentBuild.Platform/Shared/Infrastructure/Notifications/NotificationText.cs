namespace RentBuild.Platform.Shared.Infrastructure.Notifications;

/// <summary>Localized public notification copy; no credentials or personal data are embedded.</summary>
/// <remarks>RentBuild — DataFlux integration.</remarks>
public static class NotificationText
{
    public static string Title(string type, bool es) => type switch
    {
        "UserRegistered" => es ? "Cuenta registrada" : "Account registered",
        "PasswordChanged" => es ? "Contraseña actualizada" : "Password updated",
        "CompanyProfileCreated" => es ? "Perfil creado" : "Profile created",
        "CompanyProfileUpdated" => es ? "Perfil actualizado" : "Profile updated",
        "EquipmentRegistered" => es ? "Equipo registrado" : "Equipment registered",
        "EquipmentUpdated" => es ? "Equipo actualizado" : "Equipment updated",
        "EquipmentReserved" => es ? "Equipo reservado" : "Equipment reserved",
        "ReservationReleased" => es ? "Reserva liberada" : "Reservation released",
        "EquipmentRented" => es ? "Equipo entregado en alquiler" : "Equipment rented",
        "EquipmentRestricted" => es ? "Equipo en mantenimiento" : "Equipment restricted",
        "EquipmentReturned" => es ? "Equipo devuelto" : "Equipment returned",
        "EquipmentReactivated" => es ? "Equipo reactivado" : "Equipment reactivated",
        "RentalRequestSubmitted" => es ? "Nueva solicitud de alquiler" : "New rental request",
        "RentalRequestRescheduled" => es ? "Solicitud reprogramada" : "Request rescheduled",
        "RentalRequestAPPROVED" => es ? "Solicitud aprobada" : "Request approved",
        "RentalRequestREJECTED" => es ? "Solicitud rechazada" : "Request rejected",
        "RentalDelivered" => es ? "Entrega de alquiler registrada" : "Rental delivery registered",
        "RentalCompleted" => es ? "Devolución de alquiler registrada" : "Rental return registered",
        "MaintenanceRegistered" => es ? "Mantenimiento registrado" : "Maintenance registered",
        "MaintenanceAdvanced" => es ? "Mantenimiento actualizado" : "Maintenance updated",
        "IncidentReported" => es ? "Incidencia reportada" : "Incident reported",
        "IncidentResolved" => es ? "Incidencia resuelta" : "Incident resolved",
        "IncidentBecameBlocking" => es ? "Incidencia bloquea alquileres" : "Incident blocks rentals",
        "SubscriptionActivated" => es ? "Suscripción activada" : "Subscription activated",
        "SubscriptionPlanChanged" => es ? "Plan actualizado" : "Plan updated",
        "SubscriptionCancelled" => es ? "Suscripción cancelada" : "Subscription cancelled",
        _ => es ? "Actividad en RentBuild" : "RentBuild activity"
    };
}
