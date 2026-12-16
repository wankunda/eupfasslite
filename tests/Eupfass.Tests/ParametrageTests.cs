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
            Assert.DoesNotContain(r.Permissions, p => p.StartsWith("ADMIN."));                   // l'Administration reste à l'Administrateur
            Assert.False(r.Permissions.Contains(CatalogueDroits.Achat.ValiderFacture) && r.Permissions.Contains(CatalogueDroits.Achat.PayerFacture));
            Assert.False(r.Permissions.Contains(CatalogueDroits.Achat.DeciderDossier) && r.Permissions.Contains(CatalogueDroits.Achat.ValiderFacture));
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
    public void La_mise_en_route_suit_l_ordre_et_tolere_le_hors_ligne()
    {
        var vide = new EtatParametrage(null, null, null, 0, 0, 0, 0, 0, 0, 0, 0, 0);
        var etapes = ReglesMiseEnRoute.Etapes(vide);
        Assert.False(ReglesMiseEnRoute.Terminee(etapes));
        Assert.Null(etapes.Single(e => e.Titre == "Comptes").Nombre);                // hors ligne : inconnu
        Assert.True(etapes.Single(e => e.Titre == "Planning de garde").Faite);      // pas de gardien : rien à planifier

        var plein = new EtatParametrage(4, 6, 3, 1, 2, 1, 5, 20, 5, 30, 2, 0);
        etapes = ReglesMiseEnRoute.Etapes(plein);
        Assert.True(ReglesMiseEnRoute.Terminee(etapes));                            // le planning est facultatif
        Assert.False(etapes.Single(e => e.Titre == "Planning de garde").Faite);
        Assert.False(ReglesMiseEnRoute.Terminee(ReglesMiseEnRoute.Etapes(plein with { Roles = 1 }))); // seulement « Administrateur »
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
