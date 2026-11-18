namespace SmartFix.Infrastructure.Persistence.Seed;

/// <summary>All 27 Egyptian governorates with their main cities/districts.</summary>
internal static class EgyptLocations
{
    public sealed record Gov(string Code, string NameAr, string NameEn, (string Ar, string En)[] Areas);

    public static readonly Gov[] Governorates =
    {
        new("CAI", "القاهرة", "Cairo", new[]
        {
            ("مدينة نصر", "Nasr City"), ("مصر الجديدة", "Heliopolis"), ("المعادي", "Maadi"), ("الزمالك", "Zamalek"), ("وسط البلد", "Downtown"),
            ("شبرا", "Shubra"), ("القاهرة الجديدة", "New Cairo"), ("الرحاب", "El Rehab"), ("مدينتي", "Madinaty"), ("حلوان", "Helwan"),
            ("عين شمس", "Ain Shams"), ("المرج", "El Marg"), ("المطرية", "El Matareya"), ("المقطم", "Mokattam"), ("السيدة زينب", "Sayeda Zeinab"),
            ("الشروق", "El Shorouk"), ("بدر", "Badr"), ("15 مايو", "15th of May"), ("الزيتون", "El Zaytoun"), ("حدائق القبة", "Hadayek El Kobba"),
            ("جاردن سيتي", "Garden City"), ("العباسية", "Abbassia"), ("دار السلام", "Dar El Salam"), ("البساتين", "El Basatin"), ("روض الفرج", "Rod El Farag"),
            ("الساحل", "El Sahel"), ("منشية ناصر", "Manshiyat Naser"), ("السلام", "El Salam"), ("النزهة", "El Nozha"), ("التجمع الخامس", "Fifth Settlement")
        }),
        new("GIZ", "الجيزة", "Giza", new[]
        {
            ("الدقي", "Dokki"), ("المهندسين", "Mohandessin"), ("العجوزة", "Agouza"), ("الهرم", "Haram"), ("فيصل", "Faisal"),
            ("6 أكتوبر", "6th of October"), ("الشيخ زايد", "Sheikh Zayed"), ("إمبابة", "Imbaba"), ("بولاق الدكرور", "Bulaq El Dakrour"), ("الجيزة", "Giza Center"),
            ("العمرانية", "Omraniya"), ("الوراق", "Warraq"), ("كرداسة", "Kerdasa"), ("البدرشين", "Badrashin"), ("الحوامدية", "Hawamdeya"),
            ("أبو رواش", "Abu Rawash"), ("حدائق الأهرام", "Hadayek El Ahram"), ("العياط", "Al Ayyat"), ("أطفيح", "Atfih"), ("الصف", "El Saff"), ("الكيت كات", "Kit Kat"), ("حدائق أكتوبر", "Hadayek October")
        }),
        new("ALX", "الإسكندرية", "Alexandria", new[]
        {
            ("سموحة", "Smouha"), ("سيدي جابر", "Sidi Gaber"), ("ميامي", "Miami"), ("المنتزه", "Montaza"), ("المندرة", "Mandara"),
            ("سيدي بشر", "Sidi Bishr"), ("جليم", "Gleem"), ("ستانلي", "Stanley"), ("رشدي", "Roushdy"), ("سبورتنج", "Sporting"),
            ("كامب شيزار", "Camp Caesar"), ("الإبراهيمية", "Ibrahimia"), ("المنشية", "Mansheya"), ("محرم بك", "Moharam Bek"), ("العجمي", "Agami"),
            ("برج العرب", "Borg El Arab"), ("العامرية", "Amreya"), ("العصافرة", "Asafra"), ("لوران", "Louran"), ("باكوس", "Bacos"),
            ("فيكتوريا", "Victoria"), ("بحري", "Bahary"), ("كرموز", "Karmouz"), ("الدخيلة", "Dekheila"), ("أبو قير", "Abu Qir")
        }),
        new("QLY", "القليوبية", "Qalyubia", new[]
        {
            ("بنها", "Banha"), ("شبرا الخيمة", "Shubra El Kheima"), ("قليوب", "Qalyub"), ("الخانكة", "El Khanka"), ("الخصوص", "Al Khusus"),
            ("العبور", "El Obour"), ("كفر شكر", "Kafr Shukr"), ("قها", "Qaha"), ("شبين القناطر", "Shibin El Qanater"), ("طوخ", "Tukh"),
            ("القناطر الخيرية", "El Qanater El Khayreya"), ("مسطرد", "Mostorod"), ("بهتيم", "Bahtim")
        }),
        new("DKH", "الدقهلية", "Dakahlia", new[]
        {
            ("المنصورة", "Mansoura"), ("طلخا", "Talkha"), ("ميت غمر", "Mit Ghamr"), ("أجا", "Aga"), ("دكرنس", "Dekernes"),
            ("بلقاس", "Belqas"), ("شربين", "Sherbin"), ("المنزلة", "Manzala"), ("السنبلاوين", "Senbellawein"), ("جمصة", "Gamasa"),
            ("نبروه", "Nabaroh"), ("تمي الأمديد", "Temay El Amdid"), ("ميت سلسيل", "Mit Salsil"), ("بني عبيد", "Bani Ebeid"), ("المطرية", "El Matareya (Dakahlia)")
        }),
        new("SHR", "الشرقية", "Sharqia", new[]
        {
            ("الزقازيق", "Zagazig"), ("العاشر من رمضان", "10th of Ramadan"), ("بلبيس", "Belbeis"), ("منيا القمح", "Minya El Qamh"), ("أبو حماد", "Abu Hammad"),
            ("فاقوس", "Faqous"), ("أبو كبير", "Abu Kabir"), ("ههيا", "Hehia"), ("كفر صقر", "Kafr Saqr"), ("ديرب نجم", "Diarb Negm"),
            ("الحسينية", "Husseiniya"), ("مشتول السوق", "Mashtool El Souk"), ("القرين", "El Qurein"), ("أولاد صقر", "Awlad Saqr"), ("الإبراهيمية", "El Ibrahimiya"), ("الصالحية الجديدة", "El Salhiya El Gedida")
        }),
        new("MNF", "المنوفية", "Monufia", new[]
        {
            ("شبين الكوم", "Shibin El Kom"), ("منوف", "Menouf"), ("مدينة السادات", "Sadat City"), ("أشمون", "Ashmoun"), ("قويسنا", "Quesna"),
            ("تلا", "Tala"), ("الباجور", "El Bagour"), ("بركة السبع", "Berket El Sab"), ("سرس الليان", "Sers El Lyan"), ("الشهداء", "El Shohada")
        }),
        new("GHR", "الغربية", "Gharbia", new[] { ("طنطا", "Tanta"), ("المحلة الكبرى", "El Mahalla El Kubra"), ("كفر الزيات", "Kafr El Zayat"), ("زفتى", "Zefta"), ("سمنود", "Samanoud"), ("بسيون", "Basyoun"), ("قطور", "Qutour"), ("السنطة", "El Santa") }),
        new("KFS", "كفر الشيخ", "Kafr El Sheikh", new[] { ("كفر الشيخ", "Kafr El Sheikh"), ("دسوق", "Desouk"), ("بلطيم", "Baltim"), ("فوة", "Fuwwah"), ("سيدي سالم", "Sidi Salem"), ("بيلا", "Biyala"), ("قلين", "Qallin"), ("مطوبس", "Metoubes") }),
        new("BHR", "البحيرة", "Beheira", new[] { ("دمنهور", "Damanhour"), ("كفر الدوار", "Kafr El Dawwar"), ("رشيد", "Rashid"), ("إدكو", "Edku"), ("أبو المطامير", "Abu El Matamir"), ("إيتاي البارود", "Itay El Barud"), ("كوم حمادة", "Kom Hamada"), ("حوش عيسى", "Hosh Issa"), ("وادي النطرون", "Wadi El Natrun"), ("النوبارية", "El Nubariya") }),
        new("DMT", "دمياط", "Damietta", new[] { ("دمياط", "Damietta"), ("دمياط الجديدة", "New Damietta"), ("رأس البر", "Ras El Bar"), ("فارسكور", "Faraskur"), ("كفر سعد", "Kafr Saad"), ("الزرقا", "Zarqa") }),
        new("PTS", "بورسعيد", "Port Said", new[] { ("بورفؤاد", "Port Fouad"), ("العرب", "El Arab"), ("الشرق", "El Sharq"), ("المناخ", "El Manakh"), ("الزهور", "El Zohour"), ("الضواحي", "El Dawahi") }),
        new("ISM", "الإسماعيلية", "Ismailia", new[] { ("الإسماعيلية", "Ismailia"), ("فايد", "Fayed"), ("القنطرة", "Qantara"), ("أبو صوير", "Abu Suwir"), ("التل الكبير", "Tell El Kebir") }),
        new("SUZ", "السويس", "Suez", new[] { ("السويس", "Suez"), ("الأربعين", "Arbaeen"), ("عتاقة", "Ataqah"), ("فيصل", "Faisal (Suez)"), ("الجناين", "Ganayen") }),
        new("NSI", "شمال سيناء", "North Sinai", new[] { ("العريش", "El Arish"), ("الشيخ زويد", "Sheikh Zuweid"), ("بئر العبد", "Bir El Abd"), ("رفح", "Rafah") }),
        new("SSI", "جنوب سيناء", "South Sinai", new[] { ("شرم الشيخ", "Sharm El Sheikh"), ("دهب", "Dahab"), ("نويبع", "Nuweiba"), ("الطور", "El Tor"), ("سانت كاترين", "Saint Catherine"), ("رأس سدر", "Ras Sedr") }),
        new("RSE", "البحر الأحمر", "Red Sea", new[] { ("الغردقة", "Hurghada"), ("سفاجا", "Safaga"), ("القصير", "El Qoseir"), ("مرسى علم", "Marsa Alam"), ("رأس غارب", "Ras Gharib"), ("الجونة", "El Gouna") }),
        new("MTR", "مطروح", "Matrouh", new[] { ("مرسى مطروح", "Marsa Matrouh"), ("العلمين", "El Alamein"), ("سيوة", "Siwa"), ("سيدي براني", "Sidi Barrani"), ("الضبعة", "El Dabaa"), ("الحمام", "El Hamam") }),
        new("FYM", "الفيوم", "Fayoum", new[] { ("الفيوم", "Fayoum"), ("سنورس", "Sinnuris"), ("إبشواي", "Ibsheway"), ("طامية", "Tamiya"), ("إطسا", "Itsa"), ("يوسف الصديق", "Yusuf El Seddik") }),
        new("BNS", "بني سويف", "Beni Suef", new[] { ("بني سويف", "Beni Suef"), ("الواسطى", "El Wasta"), ("ناصر", "Nasser"), ("إهناسيا", "Ihnasia"), ("ببا", "Biba"), ("الفشن", "El Fashn"), ("سمسطا", "Somosta"), ("بني سويف الجديدة", "New Beni Suef") }),
        new("MNY", "المنيا", "Minya", new[] { ("المنيا", "Minya"), ("ملوي", "Mallawi"), ("سمالوط", "Samalut"), ("بني مزار", "Beni Mazar"), ("مغاغة", "Maghagha"), ("مطاي", "Matay"), ("أبو قرقاص", "Abu Qurqas"), ("دير مواس", "Deir Mawas"), ("المنيا الجديدة", "New Minya") }),
        new("AST", "أسيوط", "Asyut", new[] { ("أسيوط", "Asyut"), ("ديروط", "Dairut"), ("منفلوط", "Manfalut"), ("أبنوب", "Abnub"), ("القوصية", "El Qusiya"), ("أبو تيج", "Abu Tig"), ("ساحل سليم", "Sahel Selim"), ("البداري", "El Badari"), ("أسيوط الجديدة", "New Asyut") }),
        new("SHG", "سوهاج", "Sohag", new[] { ("سوهاج", "Sohag"), ("أخميم", "Akhmim"), ("جرجا", "Girga"), ("طهطا", "Tahta"), ("طما", "Tima"), ("البلينا", "El Balyana"), ("جهينة", "Juhayna"), ("المراغة", "El Maragha"), ("سوهاج الجديدة", "New Sohag") }),
        new("QNA", "قنا", "Qena", new[] { ("قنا", "Qena"), ("نجع حمادي", "Nag Hammadi"), ("قوص", "Qus"), ("دشنا", "Dishna"), ("أبو تشت", "Abu Tesht"), ("فرشوط", "Farshut"), ("نقادة", "Naqada"), ("قفط", "Qift") }),
        new("LXR", "الأقصر", "Luxor", new[] { ("الأقصر", "Luxor"), ("الكرنك", "Karnak"), ("إسنا", "Esna"), ("أرمنت", "Armant"), ("الطود", "El Tod"), ("البياضية", "El Bayadiya"), ("طيبة الجديدة", "New Tiba") }),
        new("ASW", "أسوان", "Aswan", new[] { ("أسوان", "Aswan"), ("كوم أمبو", "Kom Ombo"), ("إدفو", "Edfu"), ("دراو", "Daraw"), ("نصر النوبة", "Nasr El Nuba"), ("أبو سمبل", "Abu Simbel"), ("أسوان الجديدة", "New Aswan") }),
        new("WAD", "الوادي الجديد", "New Valley", new[] { ("الخارجة", "Kharga"), ("الداخلة", "Dakhla"), ("الفرافرة", "Farafra"), ("باريس", "Baris"), ("بلاط", "Balat") }),
    };
}
