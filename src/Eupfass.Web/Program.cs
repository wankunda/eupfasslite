using System.Globalization;
using Eupfass.Serveur;
using Eupfass.Web.Components;

var builder = WebApplication.CreateBuilder(args);

// 1. Les services du serveur (base SQL Server, synchronisation, modules)
var chaine = builder.Configuration.GetConnectionString("Eupfass")
             ?? throw new InvalidOperationException("Chaîne de connexion « Eupfass » absente (appsettings.json).");
builder.Services.AddEupfassServeur(chaine);

// 2. Les pages du site vitrine (rendu statique : chaque page est du HTML simple)
builder.Services.AddRazorComponents();

var app = builder.Build();

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = new CultureInfo("fr-FR");

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapEupfassApi();                 // toutes les adresses /api/...
app.MapRazorComponents<App>();       // toutes les pages du site

app.Run();

// Rend la classe Program visible pour de futurs tests d'intégration (WebApplicationFactory)
public partial class Program;
