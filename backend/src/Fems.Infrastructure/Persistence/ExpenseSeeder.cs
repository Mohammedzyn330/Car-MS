using Fems.Application.Settings;
using Fems.Domain.Expenses;
using Fems.Domain.Settings;
using Microsoft.EntityFrameworkCore;

namespace Fems.Infrastructure.Persistence;

/// <summary>
/// The categories of BRD §5 for an empty database, and every setting that is not there yet.
/// What the admin changed stays as it is.
/// </summary>
internal static class ExpenseSeeder
{
    public static void Seed(DbContext db)
    {
        if (!db.Set<ExpenseCategory>().Any()) AddCategories(db);

        var known = db.Set<SystemSetting>().Select(s => s.Key).ToHashSet();
        db.AddRange(SettingKeys.All.Where(d => !known.Contains(d.Key)).Select(d =>
            new SystemSetting { Key = d.Key, ValueType = d.ValueType, Value = d.StartValue }));

        db.SaveChanges();
    }

    private static void AddCategories(DbContext db)
    {
        // The last value of an item: it starts with VAT.
        Add("Fuel and daily operations", "الوقود والتشغيل اليومي", vat: true,
            ("Petrol", "بنزين", true),
            ("Diesel", "ديزل", true),
            ("Other approved fuel", "وقود آخر معتمد", true),
            ("Washing", "غسيل", true),
            ("Interior cleaning", "تنظيف داخلي", true),
            ("Parking", "مواقف", true),
            ("Tolls", "رسوم الطرق", true),
            ("Roadside assistance", "مساعدة على الطريق", true));
        Add("Tires and batteries", "الإطارات والبطاريات", vat: true,
            ("Tire purchase or replacement", "شراء أو تبديل الإطارات", true),
            ("Puncture repair", "إصلاح ثقب الإطار", true),
            ("Balancing", "ترصيص الإطارات", true),
            ("Wheel alignment", "وزن الأذرعة", true),
            ("Tire rotation", "تدوير الإطارات", true),
            ("Battery replacement", "تبديل البطارية", true),
            ("Battery testing", "فحص البطارية", true),
            ("Battery charging", "شحن البطارية", true));
        Add("Regular maintenance", "الصيانة الدورية", vat: true,
            ("Engine oil", "زيت المحرك", true),
            ("Oil filter", "فلتر الزيت", true),
            ("Air filter", "فلتر الهواء", true),
            ("AC filter", "فلتر المكيف", true),
            ("Scheduled servicing", "صيانة مجدولة", true),
            ("Coolant", "سائل التبريد", true),
            ("Brake fluid", "زيت الفرامل", true),
            ("Transmission fluid", "زيت ناقل الحركة", true));
        Add("Mechanical repairs", "الإصلاحات الميكانيكية", vat: true,
            ("Engine", "المحرك", true),
            ("Gearbox", "ناقل الحركة", true),
            ("Brakes", "الفرامل", true),
            ("Suspension", "نظام التعليق", true),
            ("Radiator", "الرديتر", true),
            ("Clutch", "الكلتش", true),
            ("Cooling system", "نظام التبريد", true));
        Add("Electrical and AC", "الكهرباء والتكييف", vat: true,
            ("AC gas", "غاز المكيف", true),
            ("AC compressor", "ضاغط المكيف", true),
            ("Alternator", "الدينمو", true),
            ("Starter", "السلف", true),
            ("Wiring", "الأسلاك الكهربائية", true),
            ("Lights", "الأنوار", true),
            ("Sensors", "الحساسات", true),
            ("Diagnostics", "فحص الأعطال", true));
        Add("Body and exterior", "الهيكل الخارجي", vat: true,
            ("Accident repairs", "إصلاح أضرار الحوادث", true),
            ("Painting", "دهان", true),
            ("Dents", "إصلاح الصدمات", true),
            ("Windshield", "الزجاج الأمامي", true),
            ("Glass", "الزجاج", true),
            ("Mirrors", "المرايا", true),
            ("Bodywork", "أعمال الهيكل", true));
        Add("Legal and administrative", "الرسوم النظامية والإدارية", vat: true,
            ("Insurance", "التأمين", true),
            ("Istimara renewal", "تجديد الاستمارة", false),
            ("Fahas", "الفحص الدوري", true),
            ("Authorized vehicle fees", "رسوم المركبة المعتمدة", false));
        Add("Other", "أخرى", vat: true,
            ("Towing", "سحب المركبة", true),
            ("Spare parts", "قطع غيار", true),
            ("Accessories", "إكسسوارات", true),
            ("Emergency repairs", "إصلاحات طارئة", true),
            ("Approved miscellaneous expenses", "مصروفات متنوعة معتمدة", true));
        Add("Traffic fines", "المخالفات المرورية", vat: false).IsFine = true; // Decision Q3.

        ExpenseCategory Add(string nameEn, string nameAr, bool vat, params (string NameEn, string NameAr, bool Vat)[] items)
        {
            var group = new ExpenseCategory { NameEn = nameEn, NameAr = nameAr, VatApplicableByDefault = vat };
            db.Add(group);
            db.AddRange(items.Select(i => new ExpenseCategory
            {
                Parent = group, NameEn = i.NameEn, NameAr = i.NameAr, VatApplicableByDefault = i.Vat,
            }));
            return group;
        }
    }
}
