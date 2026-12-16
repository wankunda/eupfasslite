namespace Eupfass.Domaine.Site;

/// <summary>
/// Le fichier Excel de l'historique (même présentation que celui de la Suite) : feuilles PROJET, MISSIONS, PAIEMENTS
/// et CONTRATS, titres en ligne 1. Le poste FABRIQUE le modèle vierge et LIT le fichier rempli avec ces mêmes titres.
/// Les écarts et les taux n'y sont pas : le site les calcule.
/// </summary>
public static class ModeleHistorique
{
    public const string FeuilleProjets = "PROJET", FeuilleMissions = "MISSIONS", FeuillePaiements = "PAIEMENTS", FeuilleContrats = "CONTRATS";

    public const string Projet = "Programme/projet", Sigle = "Sigle", Bailleur = "Bailleur de fonds", DateDebut = "Date début",
        DateFin = "Date fin", Budget = "Budget", Execution = "Exécution budgétaire", Ineligibles = "Dépenses inéligibles",
        Monnaie = "Monnaie", Structure = "Structure", TypeStructure = "Type de structure", ZoneSante = "Zone de santé",
        DossiersDeclares = "Dossiers déclarés", DossiersValides = "Dossiers validés", Periode = "Période",
        MontantDeclare = "Montant déclaré", MontantValide = "Montant validé", Valeur = "Valeur";

    /// <summary>Une colonne : son titre, si elle est obligatoire, et l'aide affichée en commentaire du titre.</summary>
    public sealed record Colonne(string Titre, bool Obligatoire, string Aide);

    public sealed record Feuille(string Nom, string Description, IReadOnlyList<Colonne> Colonnes);

    public static readonly IReadOnlyList<Feuille> Feuilles =
    [
        new(FeuilleProjets, "Programmes et projets : période, budget et exécution.",
        [
            new(Projet, true, "Nom du programme ou projet. Les autres feuilles le citent à l'identique."),
            new(Sigle, false, "Sigle court, facultatif."),
            new(Bailleur, false, "Bailleur de fonds, facultatif."),
            new(DateDebut, false, "Début du projet (jj/mm/aaaa)."),
            new(DateFin, false, "Fin du projet (jj/mm/aaaa)."),
            new(Budget, false, "Budget total, ou un texte comme « non communiqué »."),
            new(Execution, false, "Montant dépensé, ou un texte comme « en cours »."),
            new(Ineligibles, false, "Dépenses inéligibles, ou un texte comme « en cours »."),
            new(Monnaie, false, "CDF, USD ou EURO (USD si vide)."),
        ]),
        new(FeuilleMissions, "Missions de vérification : une ligne = une structure vérifiée pour une période.",
        [
            new(Projet, true, "Nom exact d'un projet de la feuille PROJET, ou d'un projet de Lite."),
            new(DateDebut, true, "Premier jour de la période vérifiée (jj/mm/aaaa)."),
            new(DateFin, true, "Dernier jour de la période vérifiée (jj/mm/aaaa)."),
            new(Structure, true, "Nom de la structure de santé."),
            new(TypeStructure, false, "CS, HGR... (facultatif)."),
            new(ZoneSante, false, "Zone de santé de la structure (facultatif)."),
            new(DossiersDeclares, true, "Nombre de dossiers déclarés (= vérifiés)."),
            new(DossiersValides, true, "Nombre de dossiers validés (au plus le nombre déclaré)."),
        ]),
        new(FeuillePaiements, "Paiements : ce qu'une structure a déclaré et ce qui a été validé, pour un mois.",
        [
            new(Projet, true, "Nom exact d'un projet de la feuille PROJET, ou d'un projet de Lite."),
            new(Structure, true, "Nom de la structure de santé payée."),
            new(Periode, true, "Mois payé : « 01/2023 » ou une date du mois."),
            new(MontantDeclare, true, "Montant déclaré par la structure."),
            new(MontantValide, true, "Montant validé (payé)."),
            new(Monnaie, false, "CDF, USD ou EURO. Si vide : la monnaie du projet."),
        ]),
        new(FeuilleContrats, "Contrats signés entre un projet et une structure.",
        [
            new(Projet, true, "Nom exact d'un projet de la feuille PROJET, ou d'un projet de Lite."),
            new(Structure, true, "Nom de la structure de santé."),
            new(Valeur, true, "Valeur du contrat."),
            new(Monnaie, false, "CDF, USD ou EURO. Si vide : la monnaie du projet."),
            new(DateDebut, true, "Début du contrat (jj/mm/aaaa)."),
            new(DateFin, true, "Fin du contrat (jj/mm/aaaa)."),
        ]),
    ];
}

/// <summary>Ce que le poste envoie au serveur : l'historique lu dans le fichier. Il REMPLACE l'historique existant.</summary>
public sealed record DemandeImportHistorique(string? NomFichier, Historique Historique);

/// <summary>Ce que le serveur garde aujourd'hui (écran Administration).</summary>
public sealed record ApercuHistorique(int Projets, int Missions, int Paiements, int Contrats, DateTime? DernierImport, string? ParQui, string? NomFichier);

/// <summary>
/// Les contrôles de l'historique, faits sur le poste (pour montrer les erreurs avant l'envoi) puis REFAITS
/// par le serveur. S'il reste une seule erreur, rien n'est enregistré.
/// </summary>
public static class ReglesHistorique
{
    public const int MaxLignes = 20_000;

    /// <param name="projetsLite">Les noms des projets de Lite : une feuille peut les citer sans les mettre dans PROJET.</param>
    public static List<string> Controler(Historique h, IEnumerable<string> projetsLite)
    {
        var erreurs = new List<string>();
        if (h.NombreLignes == 0) erreurs.Add("Le fichier ne contient aucune ligne.");
        if (h.NombreLignes > MaxLignes) erreurs.Add($"Trop de lignes ({h.NombreLignes}) : {MaxLignes} au plus.");

        var connus = h.Projets.Select(p => ReglesStatistiques.Cle(p.Designation)).Concat(projetsLite.Select(ReglesStatistiques.Cle)).ToHashSet();
        void Projet(string feuille, string description, string projet)
        {
            if (string.IsNullOrWhiteSpace(projet)) erreurs.Add($"{feuille}, {description} : le projet est obligatoire.");
            else if (!connus.Contains(ReglesStatistiques.Cle(projet)))
                erreurs.Add($"{feuille}, {description} : projet « {projet} » inconnu (ni dans la feuille PROJET, ni dans Lite).");
        }
        void Texte(string feuille, string description, string? valeur, string colonne, int max, bool obligatoire = false)
        {
            if (obligatoire && string.IsNullOrWhiteSpace(valeur)) erreurs.Add($"{feuille}, {description} : « {colonne} » est obligatoire.");
            else if (valeur?.Length > max) erreurs.Add($"{feuille}, {description} : « {colonne} » dépasse {max} caractères.");
        }
        void Doublons<T>(string feuille, IEnumerable<T> lignes, Func<T, object> cle, Func<T, string> description)
        {
            foreach (var groupe in lignes.GroupBy(cle).Where(g => g.Count() > 1))
                erreurs.Add($"{feuille} : la ligne {description(groupe.First())} apparaît {groupe.Count()} fois.");
        }

        foreach (var p in h.Projets)
        {
            var d = $"« {p.Designation} »";
            Texte(ModeleHistorique.FeuilleProjets, d, p.Designation, ModeleHistorique.Projet, 500, obligatoire: true);
            Texte(ModeleHistorique.FeuilleProjets, d, p.Sigle, ModeleHistorique.Sigle, 50);
            Texte(ModeleHistorique.FeuilleProjets, d, p.Bailleur, ModeleHistorique.Bailleur, 100);
            Texte(ModeleHistorique.FeuilleProjets, d, p.BudgetTexte, ModeleHistorique.Budget, 100);
            Texte(ModeleHistorique.FeuilleProjets, d, p.ExecutionTexte, ModeleHistorique.Execution, 100);
            Texte(ModeleHistorique.FeuilleProjets, d, p.IneligiblesTexte, ModeleHistorique.Ineligibles, 100);
            if (p.DateDebut > p.DateFin) erreurs.Add($"{ModeleHistorique.FeuilleProjets}, {d} : la date de fin est avant la date de début.");
            if (p.Budget < 0 || p.Execution < 0 || p.Ineligibles < 0) erreurs.Add($"{ModeleHistorique.FeuilleProjets}, {d} : un montant est négatif.");
        }
        Doublons(ModeleHistorique.FeuilleProjets, h.Projets, p => ReglesStatistiques.Cle(p.Designation), p => $"« {p.Designation} »");

        foreach (var m in h.Missions)
        {
            var d = $"« {m.Structure} » du {m.DateDebut:dd/MM/yyyy}";
            Projet(ModeleHistorique.FeuilleMissions, d, m.Projet);
            Texte(ModeleHistorique.FeuilleMissions, d, m.Structure, ModeleHistorique.Structure, 250, obligatoire: true);
            Texte(ModeleHistorique.FeuilleMissions, d, m.TypeStructure, ModeleHistorique.TypeStructure, 50);
            Texte(ModeleHistorique.FeuilleMissions, d, m.ZoneSante, ModeleHistorique.ZoneSante, 100);
            if (m.DateDebut > m.DateFin) erreurs.Add($"{ModeleHistorique.FeuilleMissions}, {d} : la date de fin est avant la date de début.");
            if (m.DossiersDeclares < 0 || m.DossiersValides < 0) erreurs.Add($"{ModeleHistorique.FeuilleMissions}, {d} : un nombre de dossiers est négatif.");
            if (m.DossiersValides > m.DossiersDeclares) erreurs.Add($"{ModeleHistorique.FeuilleMissions}, {d} : plus de dossiers validés que de dossiers déclarés.");
        }
        Doublons(ModeleHistorique.FeuilleMissions, h.Missions,
            m => (ReglesStatistiques.Cle(m.Projet), ReglesStatistiques.Cle(m.Structure), m.DateDebut, m.DateFin), m => $"« {m.Structure} » du {m.DateDebut:dd/MM/yyyy}");

        foreach (var p in h.Paiements)
        {
            var d = $"« {p.Structure} » de {p.Mois:MM/yyyy}";
            Projet(ModeleHistorique.FeuillePaiements, d, p.Projet);
            Texte(ModeleHistorique.FeuillePaiements, d, p.Structure, ModeleHistorique.Structure, 250, obligatoire: true);
            if (p.Mois.Day != 1) erreurs.Add($"{ModeleHistorique.FeuillePaiements}, {d} : la période doit être un mois.");
            if (p.MontantDeclare < 0 || p.MontantValide < 0) erreurs.Add($"{ModeleHistorique.FeuillePaiements}, {d} : un montant est négatif.");
        }
        Doublons(ModeleHistorique.FeuillePaiements, h.Paiements,
            p => (ReglesStatistiques.Cle(p.Projet), ReglesStatistiques.Cle(p.Structure), p.Mois, p.Monnaie), p => $"« {p.Structure} » de {p.Mois:MM/yyyy}");

        foreach (var c in h.Contrats)
        {
            var d = $"« {c.Structure} » du {c.DateDebut:dd/MM/yyyy}";
            Projet(ModeleHistorique.FeuilleContrats, d, c.Projet);
            Texte(ModeleHistorique.FeuilleContrats, d, c.Structure, ModeleHistorique.Structure, 250, obligatoire: true);
            if (c.DateDebut > c.DateFin) erreurs.Add($"{ModeleHistorique.FeuilleContrats}, {d} : la date de fin est avant la date de début.");
            if (c.Valeur < 0) erreurs.Add($"{ModeleHistorique.FeuilleContrats}, {d} : la valeur est négative.");
        }
        Doublons(ModeleHistorique.FeuilleContrats, h.Contrats,
            c => (ReglesStatistiques.Cle(c.Projet), ReglesStatistiques.Cle(c.Structure), c.DateDebut), c => $"« {c.Structure} » du {c.DateDebut:dd/MM/yyyy}");

        return erreurs;
    }
}
