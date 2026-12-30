using backend.Data;
using backend.Models;
using Microsoft.EntityFrameworkCore;

namespace backend.Students;

/// <summary>
/// The skills that the shared list starts with (D102): common ones of every field, so that students can pick theirs before
/// challenges name any. The names are in English, because the text AI compares them; the website shows them in Arabic too
/// (<c>SkillNames</c> there, compared with this list by a test).
/// </summary>
public static class SkillCatalog
{
    /// <summary>For students of every field.</summary>
    public static readonly string[] General =
    [
        "Communication", "Teamwork", "Problem solving", "Critical thinking", "Creative thinking", "Time management",
        "Leadership", "Project management", "Presentation skills", "Research", "Report writing", "Data analysis",
        "Microsoft Excel", "Microsoft Office", "Arabic writing", "English writing", "Negotiation", "Event planning",
        "Volunteering"
    ];

    /// <summary>By the names of the default categories (<c>CategorySeeder.Defaults</c>). A skill can be in several fields.</summary>
    public static readonly IReadOnlyDictionary<string, string[]> ByField = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
    {
        ["Computer Science"] =
        [
            "Python", "Java", "C++", "C", "SQL", "Algorithms", "Data structures", "Databases", "Operating systems", "Linux",
            "Git", "Machine learning", "Web development", "Computer networks"
        ],
        ["Software Engineering"] =
        [
            "C#", "Java", "JavaScript", "TypeScript", "HTML and CSS", "Web development", "Mobile app development",
            "Backend development", "Frontend development", "Software design", "Software testing", "API design", "Databases",
            "React", "Flutter", "ASP.NET Core", "Docker", "Git"
        ],
        ["Computer Engineering"] =
        [
            "Embedded systems", "Microcontrollers", "Arduino", "Digital circuit design", "Computer networks",
            "Internet of Things", "Robotics", "C", "C++", "Linux"
        ],
        ["Data Science and Artificial Intelligence"] =
        [
            "Python", "R", "SQL", "Statistics", "Machine learning", "Deep learning", "Data analysis", "Data visualization",
            "Data cleaning", "Natural language processing", "Computer vision", "Power BI", "Tableau"
        ],
        ["Cybersecurity"] =
        [
            "Network security", "Penetration testing", "Cryptography", "Risk assessment", "Incident response", "Secure coding",
            "Digital forensics", "Computer networks", "Linux", "Python"
        ],
        ["Information Systems"] =
        [
            "Business analysis", "Systems analysis", "Requirements gathering", "Business process modeling", "ERP systems",
            "Databases", "SQL", "Power BI", "Project management", "Web development"
        ],
        ["Electrical Engineering"] =
        [
            "Circuit design", "Electronics", "Power systems", "Control systems", "PLC programming", "Signal processing",
            "Renewable energy", "Solar energy systems", "MATLAB", "AutoCAD"
        ],
        ["Mechanical Engineering"] =
        [
            "SolidWorks", "AutoCAD", "3D modeling", "3D printing", "Thermodynamics", "Fluid mechanics", "Materials science",
            "Manufacturing processes", "HVAC design", "Mechanical maintenance", "MATLAB"
        ],
        ["Civil Engineering"] =
        [
            "AutoCAD", "Revit", "Structural analysis", "Concrete design", "Surveying", "Quantity surveying",
            "Construction management", "Road design", "Water resources", "Geotechnical engineering",
            "Geographic information systems (GIS)"
        ],
        ["Industrial Engineering"] =
        [
            "Process improvement", "Lean manufacturing", "Six Sigma", "Quality control", "Supply chain management",
            "Inventory management", "Operations research", "Simulation", "Occupational safety", "Statistics"
        ],
        ["Chemical Engineering"] =
        [
            "Chemical process design", "Process safety", "Process simulation", "Heat transfer", "Water treatment",
            "Waste management", "Environmental impact assessment", "Laboratory work", "Quality control"
        ],
        ["Architecture"] =
        [
            "Architectural design", "Interior design", "Urban planning", "Landscape design", "Sustainable design",
            "Architectural rendering", "Model making", "AutoCAD", "Revit", "SketchUp", "3ds Max"
        ],
        ["Business Administration"] =
        [
            "Business planning", "Strategic planning", "Feasibility studies", "Market research", "Human resources",
            "Operations management", "Entrepreneurship", "Customer service", "Sales", "Project management", "Microsoft Excel",
            "Negotiation"
        ],
        ["Accounting and Finance"] =
        [
            "Accounting", "Bookkeeping", "Cost accounting", "Auditing", "Taxation", "Budgeting", "Financial analysis",
            "Financial modeling", "Islamic finance", "Microsoft Excel", "Power BI"
        ],
        ["Marketing"] =
        [
            "Digital marketing", "Social media management", "Content writing", "Copywriting", "Branding",
            "Advertising campaigns", "Search engine optimization (SEO)", "Google Analytics", "Market research",
            "Consumer behavior", "Graphic design"
        ],
        ["Economics"] =
        [
            "Economic analysis", "Econometrics", "Forecasting", "Policy analysis", "Survey design", "Statistics",
            "Data analysis", "SPSS", "Stata", "Microsoft Excel"
        ],
        ["Pharmacy"] =
        [
            "Pharmacology", "Clinical pharmacy", "Drug interactions", "Patient counseling", "Pharmaceutical manufacturing",
            "Pharmacovigilance", "Good manufacturing practice (GMP)", "Laboratory work", "Health education"
        ],
        ["Medicine"] =
        [
            "Clinical research", "Patient care", "Medical terminology", "First aid", "Anatomy", "Epidemiology",
            "Public health", "Health education", "Medical writing", "Biostatistics"
        ],
        ["Nursing"] =
        [
            "Patient care", "Nursing care planning", "Vital signs monitoring", "Infection control", "Emergency care",
            "Elderly care", "First aid", "Health education", "Medical terminology"
        ],
        ["Dentistry"] =
        [
            "Oral health education", "Dental hygiene", "Restorative dentistry", "Orthodontics", "Dental radiography",
            "Infection control", "Patient care", "Medical terminology"
        ],
        ["Biology"] =
        [
            "Laboratory work", "Microbiology", "Molecular biology", "Genetics", "Bioinformatics", "Ecology", "Microscopy",
            "Biostatistics", "Research"
        ],
        ["Chemistry"] =
        [
            "Laboratory work", "Laboratory safety", "Analytical chemistry", "Organic chemistry", "Environmental chemistry",
            "Chromatography", "Spectroscopy", "Quality control", "Research"
        ],
        ["Law"] =
        [
            "Legal research", "Legal writing", "Contract drafting", "Commercial law", "Labor law", "Intellectual property",
            "Data protection", "Human rights", "Mediation", "Regulatory compliance"
        ],
        ["Graphic Design"] =
        [
            "Graphic design", "Adobe Photoshop", "Adobe Illustrator", "Adobe InDesign", "Figma", "Logo design", "Typography",
            "Arabic calligraphy", "Illustration", "Motion graphics", "User interface design", "User experience design",
            "Branding"
        ],
        ["Media and Communication"] =
        [
            "Video editing", "Photography", "Journalism", "News writing", "Interviewing", "Scriptwriting",
            "Podcast production", "Public relations", "Social media management", "Content writing", "Adobe Premiere Pro"
        ],
        ["Education"] =
        [
            "Lesson planning", "Curriculum development", "Classroom management", "Educational assessment", "E-learning design",
            "Educational games", "Special education", "Child development", "Training delivery", "Presentation skills"
        ],
        ["Languages and Translation"] =
        [
            "Arabic and English translation", "Interpreting", "Subtitling", "Localization", "Proofreading", "Text editing",
            "Language teaching", "Linguistics", "French", "German", "Spanish", "Arabic writing", "English writing"
        ],
    };

    public static readonly IReadOnlyList<string> All =
        General.Concat(ByField.Values.SelectMany(names => names)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    /// <summary>For comparing in the database, which does not ignore capitals on its own.</summary>
    public static readonly string[] AllInLowerCase = [.. All.Select(name => name.ToLowerInvariant())];
}

public static class SkillText
{
    /// <summary>One space between words and none around the name.</summary>
    public static string Clean(string name) => string.Join(' ', name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}

/// <summary>Adds the skills of <see cref="SkillCatalog"/> that the list does not have yet, at every start.</summary>
public static class SkillSeeder
{
    private const long NewSkillsLock = 0x5442_534B_494C; // any number that no other lock uses

    /// <summary>New skills are added by one request, or one starting server, at a time (D35). Held until the transaction ends.</summary>
    public static Task HoldNewSkillsAsync(AppDbContext db, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({NewSkillsLock})", ct);

    public static async Task SeedAsync(IServiceProvider services, ILogger logger, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await HoldNewSkillsAsync(db, ct);
        var known = await db.Skills.Where(s => SkillCatalog.AllInLowerCase.Contains(s.Name.ToLower())).Select(s => s.Name).ToListAsync(ct);
        var missing = SkillCatalog.All.Except(known, StringComparer.OrdinalIgnoreCase).ToList();
        if (missing.Count == 0)
            return;
        db.Skills.AddRange(missing.Select(name => new Skill { Name = name }));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        logger.LogInformation("Added {Count} skills to the shared list.", missing.Count);
    }
}
