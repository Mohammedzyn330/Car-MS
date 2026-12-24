using Fems.Domain.Vehicles;
using Microsoft.EntityFrameworkCore;

namespace Fems.Infrastructure.Persistence;

/// <summary>First choices for an empty database (BRD §4.3). The admin can change them, and they never come back.</summary>
internal static class VehicleSeeder
{
    public static void Seed(DbContext db)
    {
        if (!db.Set<VehicleType>().Any())
        {
            db.AddRange(
                new VehicleType { NameEn = "Car", NameAr = "سيارة" },
                new VehicleType { NameEn = "Van", NameAr = "فان" },
                new VehicleType { NameEn = "Truck", NameAr = "شاحنة" });
        }

        if (!db.Set<VehicleAssignmentType>().Any())
        {
            db.AddRange(
                new VehicleAssignmentType { NameEn = "Permanent", NameAr = "دائم" },
                new VehicleAssignmentType { NameEn = "Temporary", NameAr = "مؤقت", RequiresLastDay = true },
                new VehicleAssignmentType { NameEn = "Pool (shared)", NameAr = "مشترك" });
        }

        db.SaveChanges();
    }
}
