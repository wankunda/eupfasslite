using System.Text.Json;
using ClosedXML.Excel;
using Eupfass.Domaine.Administration;
using Eupfass.Domaine.Prestations.Factures;
using Eupfass.Domaine.Synchro;
using Eupfass.Domaine.Commun;
using Eupfass.Poste;
using Eupfass.Poste.Donnees;
using Eupfass.Poste.Modules.Administration;
using Eupfass.Poste.Synchro;
using Eupfass.Serveur.Donnees;
using Eupfass.Serveur.Synchro;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Eupfass.Tests;

/// <summary>Les données du socle : saisie hors ligne, synchro vers le serveur, import Excel.</summary>
public class SocleTests
{
    [Fact]
    public async Task Une_structure_saisie_hors_ligne_arrive_sur_le_serveur_puis_sa_suppression_aussi()
    {
        using var serveur = Outils.CreerServeur();
        using var connexion = await OuvrirAsync();
        using var poste = CreerPoste(connexion, serveur.GetRequiredService<ServiceSynchro>());
        var socle = poste.GetRequiredService<ServiceSoclePoste>();

        var zone = new ZoneSante { Nom = "Kinshasa Est" };
        Assert.Null(await socle.EnregistrerAsync(zone));
        Assert.Null(await socle.EnregistrerAsync(new Structure { Nom = "CS Matete", IdZoneSante = zone.Id }));
        Assert.NotNull(await socle.EnregistrerAsync(new Structure { Nom = "" })); // règle partagée

        await poste.GetRequiredService<MoteurSynchro>().SynchroniserAsync();

        var db = serveur.GetRequiredService<EupfassDbContext>();
        var structure = await db.Structures.AsNoTracking().SingleAsync();
        Assert.Equal("CS Matete", structure.Nom);
        Assert.Equal(zone.Id, structure.IdZoneSante);

        // Modification puis suppression logique
        var liste = await socle.ListerAsync<Structure>();
        liste[0].Nom = "CS Matete II";
        await socle.EnregistrerAsync(liste[0]);
        await socle.SupprimerAsync<Structure>(liste[0].Id);
        await poste.GetRequiredService<MoteurSynchro>().SynchroniserAsync();

        structure = await db.Structures.AsNoTracking().SingleAsync();
        Assert.Equal("CS Matete II", structure.Nom);
        Assert.True(structure.EstSupprime);
        Assert.Empty(await socle.ListerAsync<Structure>());
    }

    [Fact]
    public async Task L_import_excel_relie_les_structures_aux_projets_par_leur_nom_et_signale_les_erreurs()
    {
        using var serveur = Outils.CreerServeur();
        using var connexion = await OuvrirAsync();
        using var poste = CreerPoste(connexion, serveur.GetRequiredService<ServiceSynchro>());
        var socle = poste.GetRequiredService<ServiceSoclePoste>();
        var import = poste.GetRequiredService<ImportSocle>();
        var projet = new Projet { Nom = "PDSS", TauxFondsEquite = 10 };
        await socle.EnregistrerAsync(projet);

        using var fichier = Classeur(["Nom", "Projet", "ZoneSante"],
            ["HGR Kintambo", "pdss", ""],          // nom du projet sans tenir compte des majuscules
            ["CS Inconnu", "Projet fantôme", ""],  // référence inconnue
            ["", "PDSS", ""]);                    // nom manquant

        var resultat = await import.LireAsync(nameof(Structure), fichier);

        var structure = Assert.IsType<Structure>(Assert.Single(resultat.Lignes));
        Assert.Equal(projet.Id, structure.IdProjet);
        Assert.Equal(2, resultat.Erreurs.Count);
        Assert.Equal(1, await socle.ImporterAsync(resultat.Lignes));

        // Réimporter le même fichier modifie au lieu de dupliquer
        using var fichier2 = Classeur(["Nom", "Projet", "ZoneSante"], ["HGR Kintambo", "", ""]);
        await socle.ImporterAsync((await import.LireAsync(nameof(Structure), fichier2)).Lignes);
        var structures = await socle.ListerAsync<Structure>();
        Assert.Single(structures);
        Assert.Null(structures[0].IdProjet);
    }

    [Fact]
    public async Task L_import_refuse_un_fichier_sans_les_bonnes_colonnes()
    {
        using var serveur = Outils.CreerServeur();
        using var connexion = await OuvrirAsync();
        using var poste = CreerPoste(connexion, serveur.GetRequiredService<ServiceSynchro>());
        using var fichier = Classeur(["Nom"], ["Agent X"]);

        var resultat = await poste.GetRequiredService<ImportSocle>().LireAsync(nameof(Agent), fichier);

        Assert.Empty(resultat.Lignes);
        Assert.Contains("NomComplet", Assert.Single(resultat.Erreurs));
    }

    // ---- Outils ----

    private static async Task<SqliteConnection> OuvrirAsync()
    {
        var connexion = new SqliteConnection("Data Source=:memory:");
        await connexion.OpenAsync();
        return connexion;
    }

    [Fact]
    public async Task Chaque_donnee_de_reference_demande_la_permission_de_son_module()
    {
        using var serveur = Outils.CreerServeur();
        var synchro = serveur.GetRequiredService<ServiceSynchro>();
        static OperationSynchro Ligne(Entite e) => new(Guid.NewGuid(), "X", OperationsSocle.EnregistrerSocle, e.Id,
            JsonSerializer.Serialize(new OperationsSocle.DonneesEnregistrerSocle(e.GetType().Name, JsonSerializer.Serialize(e, e.GetType()))),
            DateTime.UtcNow);

        // Le chef de cellule Achat gère projets et bailleurs, pas les agents ; la RH l'inverse
        var achat = new Acteur(Guid.NewGuid(), p => p == CatalogueDroits.Achat.GererReferentiel);
        var rh = new Acteur(Guid.NewGuid(), p => p == CatalogueDroits.Presence.GererReferentiel);
        var reponse = await synchro.EnvoyerAsync(new DemandeEnvoi([Ligne(new Bailleur { Sigle = "BM", Nom = "Banque mondiale" }),
            Ligne(new Agent { NomComplet = "Kalala" })]), achat);
        Assert.True(reponse.Resultats[0].Acceptee);
        Assert.False(reponse.Resultats[1].Acceptee);
        Assert.Contains(CatalogueDroits.Presence.GererReferentiel, reponse.Resultats[1].Message);

        reponse = await synchro.EnvoyerAsync(new DemandeEnvoi([Ligne(new Fonction { Nom = "Gardien" }), Ligne(new Projet { Nom = "PDSS" })]), rh);
        Assert.True(reponse.Resultats[0].Acceptee);
        Assert.False(reponse.Resultats[1].Acceptee);
    }

    [Fact]
    public async Task L_import_relie_projet_et_bailleur_par_sigle_et_agent_a_une_fonction_de_la_liste()
    {
        using var serveur = Outils.CreerServeur();
        using var connexion = await OuvrirAsync();
        using var poste = CreerPoste(connexion, serveur.GetRequiredService<ServiceSynchro>());
        var socle = poste.GetRequiredService<ServiceSoclePoste>();
        var import = poste.GetRequiredService<ImportSocle>();
        var bailleur = new Bailleur { Sigle = "BM", Nom = "Banque mondiale" };
        await socle.EnregistrerAsync(bailleur);
        await socle.EnregistrerAsync(new Fonction { Nom = "Gardien" });

        using var projets = Classeur(["Nom", "Bailleur", "TauxFondsEquite"], ["PDSS", "bm", "10"], ["PMNS", "Banque mondiale", ""]);
        var resultat = await import.LireAsync(nameof(Projet), projets);
        Assert.Empty(resultat.Erreurs);
        Assert.All(resultat.Lignes, l => Assert.Equal(bailleur.Id, ((Projet)l).IdBailleur));

        using var agents = Classeur(["NomComplet", "Fonction", "Succursale", "Actif"], ["Mbuyi", "GARDIEN", "", ""], ["Ilunga", "Pilote", "", ""]);
        resultat = await import.LireAsync(nameof(Agent), agents);
        Assert.Equal("Gardien", Assert.IsType<Agent>(Assert.Single(resultat.Lignes)).Fonction); // écrit comme dans la liste
        Assert.Contains("fonction", Assert.Single(resultat.Erreurs));
    }

    private static ServiceProvider CreerPoste(SqliteConnection connexion, ServiceSynchro serveur)
    {
        var services = new ServiceCollection();
        services.AddDbContext<BaseLocale>(o => o.UseSqlite(connexion));
        services.AddSingleton<ClientSynchro>(new SynchroTests.FauxClient(serveur));
        services.AddEupfassPosteSansBase();
        var poste = services.BuildServiceProvider();
        poste.GetRequiredService<BaseLocale>().Database.Migrate();
        return poste;
    }

    [Fact]
    public void Une_succursale_a_besoin_d_une_designation_et_d_un_code_court_mis_en_majuscules()
    {
        var sansNom = new Succursale { Code = "kin" };
        Assert.NotNull(ReglesSocle.RaisonRefus(sansNom));

        var codeLong = new Succursale { Nom = "Kinshasa", Code = new string('K', 21) };
        Assert.NotNull(ReglesSocle.RaisonRefus(codeLong));

        var ok = new Succursale { Nom = "Kinshasa", Code = "  kin " };
        ReglesSocle.Preparer(ok);
        Assert.Equal("KIN", ok.Code);
        Assert.Null(ReglesSocle.RaisonRefus(ok));
        Assert.Equal("Kinshasa (KIN)", ReglesSocle.Affichage(ok));
    }

    /// <summary>Fabrique un petit fichier Excel en mémoire : une ligne de titres puis les lignes.</summary>
    private static MemoryStream Classeur(string[] titres, params string[][] lignes)
    {
        using var classeur = new XLWorkbook();
        var feuille = classeur.AddWorksheet("Feuille1");
        for (var c = 0; c < titres.Length; c++) feuille.Cell(1, c + 1).Value = titres[c];
        for (var l = 0; l < lignes.Length; l++)
            for (var c = 0; c < lignes[l].Length; c++)
                feuille.Cell(l + 2, c + 1).Value = lignes[l][c];
        var flux = new MemoryStream();
        classeur.SaveAs(flux);
        flux.Position = 0;
        return flux;
    }
}
