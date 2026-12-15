// Veritabanı başlangıç verilerini hazırlar: migration uygular, roller ve admin kullanıcısını oluşturur.
// Örnek klinik, hizmet, veteriner, kullanıcı, hayvan ve aşı kayıtlarını ekler.
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinigi.Models;

namespace VeterinerKlinigi.Data;

/// <summary>
/// Veritabanını migrasyona hazırlar; roller, admin ve örnek verileri oluşturur.
/// </summary>
public static class DbSeeder
{
    // Roller: Admin (yönetici), Veteriner (hekim), Uye (hayvan sahibi).
    public const string RoleAdmin = "Admin";
    public const string RoleVeteriner = "Veteriner";
    public const string RoleUye = "Uye";

    public static async Task SeedAsync(IServiceProvider services)
    {
        var db = services.GetRequiredService<ApplicationDbContext>();
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        var config = services.GetRequiredService<IConfiguration>();

        // Migration'ları uygula.
        await db.Database.MigrateAsync();

        // Roller.
        foreach (var role in new[] { RoleAdmin, RoleVeteriner, RoleUye })
        {
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole(role));
        }

        // Admin kullanıcısı (ödev: g171210379@sakarya.edu.tr / sau).
        // Admin rolü kullanıcı oluşturulduğunda atanır; e-posta/şifre Admin:Email / Admin:Password ile geçersiz kılınabilir.
        var adminEmail = config["Admin:Email"] ?? "g171210379@sakarya.edu.tr";
        var adminPassword = config["Admin:Password"] ?? "sau";
        var admin = await userManager.FindByEmailAsync(adminEmail);
        if (admin == null)
        {
            admin = new ApplicationUser
            {
                UserName = adminEmail,
                Email = adminEmail,
                FullName = "Fatih Uzunoğlu",
                EmailConfirmed = true
            };
            var result = await userManager.CreateAsync(admin, adminPassword);
            if (result.Succeeded)
                await userManager.AddToRoleAsync(admin, RoleAdmin);
        }

        await SeedSampleDataAsync(db, userManager);
    }

    private static async Task SeedSampleDataAsync(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        // --- Klinik (tekrarlanabilir) ---
        var clinic = db.Clinics.FirstOrDefault();
        if (clinic == null)
        {
            clinic = new Clinic
            {
                Name = "Patili Dostlar Veteriner Kliniği",
                Address = "Adapazarı / Sakarya",
                Phone = "0264 000 00 00",
                Email = "info@patilidostlar.example",
                Description = "Küçük ve egzotik hayvanlar için modern bakım merkezi.",
                OpeningTime = new TimeSpan(9, 0, 0),
                ClosingTime = new TimeSpan(18, 0, 0)
            };
            db.Clinics.Add(clinic);
            await db.SaveChangesAsync();
        }

        // --- Hizmetler (tekrarlanabilir) ---
        var muayene = db.Services.FirstOrDefault(s => s.Name == "Genel Muayene" && s.ClinicId == clinic.Id) ?? new Service { ClinicId = clinic.Id, Name = "Genel Muayene", DurationMinutes = 30, Price = 300, Description = "Rutin sağlık kontrolü." };
        var asi = db.Services.FirstOrDefault(s => s.Name == "Aşı Uygulama" && s.ClinicId == clinic.Id) ?? new Service { ClinicId = clinic.Id, Name = "Aşı Uygulama", DurationMinutes = 15, Price = 250, Description = "Rutin aşıların uygulanması." };
        var kisl = db.Services.FirstOrDefault(s => s.Name == "Kısırlaştırma" && s.ClinicId == clinic.Id) ?? new Service { ClinicId = clinic.Id, Name = "Kısırlaştırma", DurationMinutes = 120, Price = 2500, Description = "Cerrahi kısırlaştırma operasyonu." };
        var dis = db.Services.FirstOrDefault(s => s.Name == "Diş Temizliği" && s.ClinicId == clinic.Id) ?? new Service { ClinicId = clinic.Id, Name = "Diş Temizliği", DurationMinutes = 45, Price = 800, Description = "Diş taşı temizliği." };
        var bakim = db.Services.FirstOrDefault(s => s.Name == "Tıraş ve Bakım" && s.ClinicId == clinic.Id) ?? new Service { ClinicId = clinic.Id, Name = "Tıraş ve Bakım", DurationMinutes = 60, Price = 500, Description = "Tüy bakımı ve tıraş." };

        if (muayene.Id == 0) db.Services.Add(muayene);
        if (asi.Id == 0) db.Services.Add(asi);
        if (kisl.Id == 0) db.Services.Add(kisl);
        if (dis.Id == 0) db.Services.Add(dis);
        if (bakim.Id == 0) db.Services.Add(bakim);
        await db.SaveChangesAsync();

        // --- Veterinerler (tekrarlanabilir) ---
        var vet1 = db.Veterinarians.FirstOrDefault(v => v.Email == "elif@patilidostlar.example") ?? new Veterinarian { ClinicId = clinic.Id, FullName = "Dr. Elif Yılmaz", Email = "elif@patilidostlar.example", Specialties = "Küçük Hayvan, Dermatoloji", IsActive = true };
        var vet2 = db.Veterinarians.FirstOrDefault(v => v.Email == "mert@patilidostlar.example") ?? new Veterinarian { ClinicId = clinic.Id, FullName = "Dr. Mert Demir", Email = "mert@patilidostlar.example", Specialties = "Cerrahi, Egzotik Hayvan", IsActive = true };
        if (vet1.Id == 0) db.Veterinarians.Add(vet1);
        if (vet2.Id == 0) db.Veterinarians.Add(vet2);
        await db.SaveChangesAsync();

        // --- Hekim-hizmet eşleşmeleri (tekrarlanabilir) ---
        if (!db.VeterinarianServices.Any(vs => vs.VeterinarianId == vet1.Id && vs.ServiceId == muayene.Id))
            db.VeterinarianServices.Add(new VeterinarianService { VeterinarianId = vet1.Id, ServiceId = muayene.Id });
        if (!db.VeterinarianServices.Any(vs => vs.VeterinarianId == vet1.Id && vs.ServiceId == asi.Id))
            db.VeterinarianServices.Add(new VeterinarianService { VeterinarianId = vet1.Id, ServiceId = asi.Id });
        if (!db.VeterinarianServices.Any(vs => vs.VeterinarianId == vet1.Id && vs.ServiceId == dis.Id))
            db.VeterinarianServices.Add(new VeterinarianService { VeterinarianId = vet1.Id, ServiceId = dis.Id });
        if (!db.VeterinarianServices.Any(vs => vs.VeterinarianId == vet1.Id && vs.ServiceId == bakim.Id))
            db.VeterinarianServices.Add(new VeterinarianService { VeterinarianId = vet1.Id, ServiceId = bakim.Id });
        if (!db.VeterinarianServices.Any(vs => vs.VeterinarianId == vet2.Id && vs.ServiceId == muayene.Id))
            db.VeterinarianServices.Add(new VeterinarianService { VeterinarianId = vet2.Id, ServiceId = muayene.Id });
        if (!db.VeterinarianServices.Any(vs => vs.VeterinarianId == vet2.Id && vs.ServiceId == kisl.Id))
            db.VeterinarianServices.Add(new VeterinarianService { VeterinarianId = vet2.Id, ServiceId = kisl.Id });
        if (!db.VeterinarianServices.Any(vs => vs.VeterinarianId == vet2.Id && vs.ServiceId == asi.Id))
            db.VeterinarianServices.Add(new VeterinarianService { VeterinarianId = vet2.Id, ServiceId = asi.Id });

        // --- Müsaitlik saatleri (Pzt-Cuma 09:00-17:00) (tekrarlanabilir) ---
        foreach (var day in new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday })
        {
            if (!db.Availabilities.Any(a => a.VeterinarianId == vet1.Id && a.DayOfWeek == day))
                db.Availabilities.Add(new Availability { VeterinarianId = vet1.Id, DayOfWeek = day, StartTime = new TimeSpan(9, 0, 0), EndTime = new TimeSpan(17, 0, 0) });
            if (!db.Availabilities.Any(a => a.VeterinarianId == vet2.Id && a.DayOfWeek == day))
                db.Availabilities.Add(new Availability { VeterinarianId = vet2.Id, DayOfWeek = day, StartTime = new TimeSpan(9, 0, 0), EndTime = new TimeSpan(17, 0, 0) });
        }
        await db.SaveChangesAsync();

        // --- Örnek üye (hayvan sahibi) ---
        // pamuk.sahibi@example.com / Uye123! kullanıcısı Uye rolüne eklenir.
        var owner = await userManager.FindByEmailAsync("pamuk.sahibi@example.com");
        if (owner == null)
        {
            owner = new ApplicationUser
            {
                UserName = "pamuk.sahibi@example.com",
                Email = "pamuk.sahibi@example.com",
                FullName = "Ayşe Kaya",
                EmailConfirmed = true
            };
            await userManager.CreateAsync(owner, "Uye123!");
            await userManager.AddToRoleAsync(owner, RoleUye);
        }

        // --- Örnek evcil hayvanlar (tekrarlanabilir) ---
        // 6 farklı tür: Pamuk (Kedi), Boncuk (Köpek), Cıvıl (Kuş), Zıplayan (Tavşan), Topit (Hamster), Suzi (Balık).
        // Proje sahibinin üye hesabı varsa örnek hayvanlar ona atanır; böylece
        // randevu, aşı ve hayvan yönetimi ekranlarında tüm hayvanlarla işlem yapılabilir.
        var petOwner = await userManager.FindByEmailAsync("uzunoglufatih41@gmail.com") ?? owner;

        Pet AddOrGetPet(string name, string species, string breed, DateTime birthDate, decimal weight)
        {
            var pet = db.Pets.FirstOrDefault(p => p.Name == name && (p.OwnerId == owner.Id || p.OwnerId == petOwner.Id));
            if (pet == null)
            {
                pet = new Pet { OwnerId = petOwner.Id, Name = name, Species = species, Breed = breed, BirthDate = birthDate, Weight = weight };
                db.Pets.Add(pet);
            }
            else if (pet.OwnerId != petOwner.Id)
            {
                pet.OwnerId = petOwner.Id; // Mevcut örnek hayvanı proje sahibinin hesabına taşı.
            }
            return pet;
        }

        var pamuk2 = AddOrGetPet("Pamuk", "Kedi", "Tekir", new DateTime(2021, 5, 10), 4.2m);
        var boncuk2 = AddOrGetPet("Boncuk", "Köpek", "Golden", new DateTime(2020, 3, 2), 28.5m);
        AddOrGetPet("Cıvıl", "Kuş", "Kanarya", new DateTime(2023, 8, 1), 0.1m);
        AddOrGetPet("Zıplayan", "Tavşan", "Holland Lop", new DateTime(2022, 11, 15), 2.0m);
        AddOrGetPet("Topit", "Hamster", "Suriye Hamsteri", new DateTime(2024, 2, 20), 0.05m);
        AddOrGetPet("Suzi", "Balık", "Japon Balığı", new DateTime(2024, 1, 5), 0.02m);
        await db.SaveChangesAsync();

        // --- Aşı kayıtları (tekrarlanabilir) ---
        if (!db.VaccineRecords.Any(v => v.PetId == pamuk2.Id))
            db.VaccineRecords.Add(new VaccineRecord { PetId = pamuk2.Id, VaccineName = "Kuduz", AdministeredDate = new DateTime(2026, 1, 15), NextDueDate = new DateTime(2027, 1, 15) });
        if (!db.VaccineRecords.Any(v => v.PetId == pamuk2.Id && v.VaccineName == "FVRCP"))
            db.VaccineRecords.Add(new VaccineRecord { PetId = pamuk2.Id, VaccineName = "FVRCP", AdministeredDate = new DateTime(2026, 1, 15), NextDueDate = new DateTime(2026, 12, 20) });
        if (!db.VaccineRecords.Any(v => v.PetId == boncuk2.Id))
            db.VaccineRecords.Add(new VaccineRecord { PetId = boncuk2.Id, VaccineName = "Kuduz", AdministeredDate = new DateTime(2026, 2, 1), NextDueDate = new DateTime(2027, 2, 1) });
        await db.SaveChangesAsync();

        // --- Örnek veteriner kullanıcı hesabı ---
        // dr.elif@patilidostlar.example / Vet123! kullanıcısı Veteriner rolüne alınır ve vet1'e bağlanır.
        var vetUser = await userManager.FindByEmailAsync("dr.elif@patilidostlar.example");
        if (vetUser == null)
        {
            vetUser = new ApplicationUser
            {
                UserName = "dr.elif@patilidostlar.example",
                Email = "dr.elif@patilidostlar.example",
                FullName = "Dr. Elif Yılmaz",
                EmailConfirmed = true,
                VeterinarianId = vet1.Id
            };
            await userManager.CreateAsync(vetUser, "Vet123!");
            await userManager.AddToRoleAsync(vetUser, RoleVeteriner);
        }
    }
}