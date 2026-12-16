using Eupfass.Domaine.Administration;
using Eupfass.Poste.Modules.Administration;
using Eupfass.Serveur.Synchro;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace Eupfass.Tests;

/// <summary>Lot 7 : données de départ (rôles types, mise en route, modèles Excel).</summary>
public class ParametrageTests
{
    [Fact]
    public void Les_roles_types_utilisent_des_permissions_connues_et_separent_les_taches()
    {
        foreach (var r in RolesTypes.Liste)
        {
            Assert.Null(ReglesAdministration.RaisonRefusRole(r.Nom, r.Permissions));
            // L'Administration reste à l'Administrateur ; seules les succursales (codes ADMIN.* dans la Suite) se gèrent dans Présence
            Assert.DoesNotContain(r.Permissions, p => p.StartsWith("ADMIN.")
                && p is not (CatalogueDroits.Admin.AjouterSuccursale or CatalogueDroits.Admin.ModifierSuccursale));
            Assert.False(r.Permissions.Contains(CatalogueDroits.Validation.ValiderFacture) && r.Permissions.Contains(CatalogueDroits.Paiement.MarquerPaiementPaye));
            Assert.False(r.Permissions.Contains(CatalogueDroits.Verification.ValiderDossier) && r.Permissions.Contains(CatalogueDroits.Validation.ValiderFacture));
        }
        Assert.Equal(RolesTypes.Liste.Count, RolesTypes.Liste.Select(r => r.Nom).Distinct().Count());
        // Chaque permission métier (hors Administration) est donnée par au moins un rôle type
        var donnees = RolesTypes.Liste.SelectMany(r => r.Permissions).ToHashSet();
        Assert.All(CatalogueDroits.Permissions.Where(p => !p.Code.StartsWith("ADMIN.")), p => Assert.Contains(p.Code, donnees));

        var manquants = RolesTypes.Manquants(["Administrateur", "comptable", " Accueil "]);
        Assert.Equal(RolesTypes.Liste.Count - 2, manquants.Count);
        Assert.DoesNotContain(manquants, r => r.Nom is "Comptable" or "Accueil");
    }

    [Fact]
    public async Task Chaque_modele_excel_vide_est_relu_par_l_import_sans_erreur()
    {
        using var serveur = Outils.CreerServeur();
        using var connexion = new SqliteConnection("Data Source=:memory:");
        await connexion.OpenAsync();
        using var poste = SynchroTests.CreerPoste(connexion, serveur.GetRequiredService<ServiceSynchro>());
        var import = poste.GetRequiredService<ImportSocle>();

        foreach (var type in ImportSocle.Colonnes.Keys)
        {
            using var fichier = new MemoryStream(ServiceParametragePoste.Modele(type));
            var resultat = await import.LireAsync(type, fichier);
            Assert.Empty(resultat.Erreurs);
            Assert.Empty(resultat.Lignes);
        }
    }
}
