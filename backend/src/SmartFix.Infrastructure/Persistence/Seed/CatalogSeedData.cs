using SmartFix.Domain.Enums;

namespace SmartFix.Infrastructure.Persistence.Seed;

internal static class CatalogSeedData
{
    public sealed record Cat(string Slug, string NameAr, string NameEn, string DescAr, string DescEn, string Icon, int Order, Svc[] Services);
    public sealed record Svc(string NameAr, string NameEn, PricingUnit Unit, decimal Price, string? DescAr = null, string? DescEn = null);

    public static readonly Cat[] Categories =
    {
        new("plumbing", "السباكة", "Plumbing", "إصلاح التسريبات وتمديد المواسير وتركيب الأدوات الصحية", "Leak repair, piping and sanitary installation", "plumbing", 1, new[]
        {
            new Svc("إصلاح تسريب مياه", "Water leak repair", PricingUnit.FIXED, 250, "كشف وإصلاح تسريب في المطبخ أو الحمام", "Locate and fix a kitchen or bathroom leak"),
            new Svc("تسليك الصرف", "Drain unclogging", PricingUnit.FIXED, 300),
            new Svc("تمديد مواسير مياه", "Water pipe installation", PricingUnit.METER, 120, "سعر المتر الطولي شامل التركيب", "Price per linear metre including installation"),
            new Svc("تركيب سخان مياه", "Water heater installation", PricingUnit.PIECE, 350),
            new Svc("تغيير خلاطات", "Mixer tap replacement", PricingUnit.PIECE, 200),
            new Svc("أعمال سباكة - يوم كامل", "Plumbing work - full day", PricingUnit.DAY, 900, "فني سباكة لمدة 8 ساعات", "A plumber for 8 working hours"),
        }),
        new("electricity", "الكهرباء", "Electricity", "فحص الأعطال وتمديد الأسلاك وتركيب اللوحات والإضاءة", "Fault inspection, wiring, panels and lighting", "electrical", 2, new[]
        {
            new Svc("فحص عطل كهربائي", "Electrical fault inspection", PricingUnit.FIXED, 200),
            new Svc("تركيب فيش ومفاتيح", "Socket & switch installation", PricingUnit.PIECE, 80),
            new Svc("تمديد أسلاك كهرباء", "Electrical wiring", PricingUnit.METER, 60),
            new Svc("تغيير لوحة كهرباء", "Circuit breaker panel replacement", PricingUnit.FIXED, 1200),
            new Svc("تركيب وحدات إضاءة", "Lighting fixture installation", PricingUnit.PIECE, 100),
            new Svc("كهربائي - يوم كامل", "Electrician - full day", PricingUnit.DAY, 850),
        }),
        new("ac-refrigeration", "التكييف والتبريد", "AC & Refrigeration", "تنظيف وتركيب وصيانة التكييفات والثلاجات", "AC cleaning, installation and refrigerator repair", "ac", 3, new[]
        {
            new Svc("تنظيف تكييف", "AC cleaning", PricingUnit.PIECE, 350, "غسيل الوحدة الداخلية والخارجية", "Indoor and outdoor unit wash"),
            new Svc("تركيب تكييف", "AC installation", PricingUnit.PIECE, 700),
            new Svc("شحن فريون", "Freon recharge", PricingUnit.PIECE, 600),
            new Svc("فحص وإصلاح ثلاجة", "Refrigerator inspection & repair", PricingUnit.FIXED, 300),
            new Svc("صيانة تكييفات - يوم كامل", "AC maintenance - full day", PricingUnit.DAY, 1200),
        }),
        new("carpentry", "النجارة", "Carpentry", "تركيب الأبواب والأرفف وإصلاح الأثاث", "Doors, shelving, furniture assembly and repair", "carpentry", 4, new[]
        {
            new Svc("تركيب باب", "Door installation", PricingUnit.PIECE, 450),
            new Svc("إصلاح وحدات مطبخ", "Kitchen cabinet repair", PricingUnit.FIXED, 400),
            new Svc("تركيب أرفف خشبية", "Wooden shelving installation", PricingUnit.METER, 300),
            new Svc("تجميع أثاث", "Furniture assembly", PricingUnit.PIECE, 250),
            new Svc("نجار - يوم كامل", "Carpenter - full day", PricingUnit.DAY, 800),
        }),
        new("painting", "الدهانات", "Painting", "دهان الحوائط والأسقف والأبواب وورق الحائط", "Walls, ceilings, doors and wallpaper", "painting", 5, new[]
        {
            new Svc("دهان حوائط", "Wall painting", PricingUnit.METER, 45, "سعر المتر المربع شامل المعجون", "Price per square metre including putty"),
            new Svc("دهان أسقف", "Ceiling painting", PricingUnit.METER, 55),
            new Svc("دهان أبواب وشبابيك", "Door & window painting", PricingUnit.PIECE, 180),
            new Svc("تركيب ورق حائط", "Wallpaper installation", PricingUnit.METER, 90),
            new Svc("نقاش - يوم كامل", "Painter - full day", PricingUnit.DAY, 700),
        }),
        new("cleaning", "التنظيف", "Cleaning", "تنظيف الشقق والمفروشات والخزانات", "Apartment, upholstery and tank cleaning", "cleaning", 6, new[]
        {
            new Svc("تنظيف شقة شامل", "Apartment deep cleaning", PricingUnit.FIXED, 1200),
            new Svc("تنظيف أنتريه", "Sofa cleaning", PricingUnit.PIECE, 250),
            new Svc("تنظيف سجاد", "Carpet cleaning", PricingUnit.METER, 35),
            new Svc("تنظيف خزان مياه", "Water tank cleaning", PricingUnit.FIXED, 500),
            new Svc("فريق نظافة - يوم كامل", "Cleaning crew - full day", PricingUnit.DAY, 1500),
        }),
        new("appliances", "الأجهزة المنزلية", "Home Appliances", "إصلاح الغسالات والبوتاجازات وتركيب الأجهزة", "Washing machines, ovens and appliance installation", "appliances", 7, new[]
        {
            new Svc("إصلاح غسالة", "Washing machine repair", PricingUnit.FIXED, 350),
            new Svc("إصلاح بوتاجاز / فرن", "Oven / stove repair", PricingUnit.FIXED, 300),
            new Svc("تركيب غسالة أطباق", "Dishwasher installation", PricingUnit.PIECE, 400),
            new Svc("تركيب فلتر مياه", "Water filter installation", PricingUnit.PIECE, 250),
            new Svc("زيارة فحص جهاز", "Appliance inspection visit", PricingUnit.FIXED, 150),
        }),
        new("other", "خدمات أخرى", "Other Services", "أعمال صيانة عامة وتركيبات متنوعة", "General handyman and miscellaneous installations", "other", 8, new[]
        {
            new Svc("عامل صيانة عام - يوم كامل", "General handyman - full day", PricingUnit.DAY, 600),
            new Svc("تركيب دش", "Satellite dish installation", PricingUnit.PIECE, 300),
            new Svc("تركيب مجرى ستائر", "Curtain rod installation", PricingUnit.PIECE, 120),
            new Svc("زيارة معاينة منزلية", "Home inspection visit", PricingUnit.FIXED, 200),
            new Svc("تركيب سيراميك", "Ceramic tiling", PricingUnit.METER, 150),
        }),
    };
}
