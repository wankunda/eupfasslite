using System.Globalization;
using Eupfass.Domaine.Prestations.Factures;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Eupfass.Poste.Modules.Prestations;

/// <summary>Ce qu'il faut pour fabriquer un document : la facture (avec ses dossiers), ses noms et ses montants.</summary>
public sealed record DonneesPdfFacture(Facture Facture, string? Structure, string? ZoneSante, string? Projet,
    string? NumContrat, MontantsFacture Montants);

/// <summary>
/// Les PDF d'une facture, avec la bibliothèque QuestPDF : on DÉCRIT la page en C# (en-tête, tableau, pied de page)
/// et QuestPDF fait la mise en page (sauts de page, numéros de page). Les calculs sont dans
/// <see cref="SyntheseFactures"/> (Domaine), testés sans PDF.
/// </summary>
public static class PdfFactures
{
    private static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");
    private const string Bleu = "#1D4ED8";
    private const string GrisClair = "#F2F4F7";

    static PdfFactures()
    {
        // Licence gratuite « Community » (organisation de moins d'un million de dollars de chiffre d'affaires annuel)
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public static byte[] Generer(DocumentFacture type, DonneesPdfFacture d) =>
        Document.Create(document => document.Page(page =>
        {
            // La liste générale a beaucoup de colonnes : page en largeur
            page.Size(type == DocumentFacture.ListeGenerale ? PageSizes.A4.Landscape() : PageSizes.A4);
            page.Margin(1.2f, Unit.Centimetre);
            page.DefaultTextStyle(t => t.FontSize(9));

            page.Header().Element(c => EnTete(c, SyntheseFactures.Titre(type), d));
            page.Content().PaddingTop(8).Element(c =>
            {
                switch (type)
                {
                    case DocumentFacture.ProcesVerbal: ProcesVerbal(c, d); break;
                    case DocumentFacture.Facture: FacturePdf(c, d); break;
                    default: Liste(c, type, d); break;
                }
            });
            page.Footer().AlignCenter().Text(t =>
            {
                t.Span("EUPFASS Lite · page ");
                t.CurrentPageNumber();
                t.Span(" / ");
                t.TotalPages();
            });
        })).GeneratePdf();

    private static void EnTete(IContainer conteneur, string titre, DonneesPdfFacture d) => conteneur.Column(colonne =>
    {
        colonne.Item().Text(titre).FontSize(14).Bold().FontColor(Bleu);
        colonne.Item().PaddingTop(4).Table(table =>
        {
            table.ColumnsDefinition(c => { c.ConstantColumn(90); c.RelativeColumn(); c.ConstantColumn(90); c.RelativeColumn(); });
            void Info(string libelle, string? valeur)
            {
                table.Cell().Text(libelle).SemiBold();
                table.Cell().Text(string.IsNullOrWhiteSpace(valeur) ? "—" : valeur);
            }
            Info("HGR", d.Structure);
            Info("N° de facture", d.Facture.NumFacture);
            Info("Zone de santé", d.ZoneSante);
            Info("Mois", Mois(d.Facture.Periode));
            Info("Projet", d.Projet);
            Info("Contrat", d.NumContrat);
            Info("Médecin directeur", d.Facture.Mdh);
            Info("Vérificateur", d.Facture.NomVerificateur);
        });
        colonne.Item().PaddingTop(6).LineHorizontal(1).LineColor(Bleu);
    });

    private static void Liste(IContainer conteneur, DocumentFacture type, DonneesPdfFacture d)
    {
        var dossiers = SyntheseFactures.DossiersDeLaListe(type, d.Facture.Dossiers);
        string[] titres = type switch
        {
            DocumentFacture.ListeUrgences => ["N°", "N° du dossier", "Date d'admission", "Date de sortie", "Service", "Médecin certificateur"],
            DocumentFacture.ListeIndigents => ["N°", "N° du dossier", "Date d'admission", "Date de sortie", "Service", "TM contractuel", "TM payé"],
            _ => ["N°", "Date d'admission", "Date de sortie", "N° du dossier", "Service", "TM payé", "TP compté", "TM contractuel"],
        };
        var montants = titres.Select(t => t.StartsWith("TM") || t.StartsWith("TP")).ToArray(); // colonnes alignées à droite

        conteneur.Column(colonne =>
        {
            colonne.Item().Table(table =>
            {
                table.ColumnsDefinition(c =>
                {
                    c.ConstantColumn(28);
                    foreach (var t in titres.Skip(1)) if (t is "Service" or "Médecin certificateur") c.RelativeColumn(3); else c.RelativeColumn(2);
                });
                table.Header(h => { foreach (var t in titres) h.Cell().Element(CelluleTitre).Text(t); });

                var numero = 0;
                foreach (var x in dossiers)
                {
                    numero++;
                    string[] valeurs = type switch
                    {
                        DocumentFacture.ListeUrgences => [numero.ToString(), x.NumDossier, Date(x.DateEntree), Date(x.DateSortie), x.Service, x.MedecinCertificateur ?? ""],
                        DocumentFacture.ListeIndigents => [numero.ToString(), x.NumDossier, Date(x.DateEntree), Date(x.DateSortie), x.Service, Montant(x.TmContractuel), Montant(x.TmPaye)],
                        _ => [numero.ToString(), Date(x.DateEntree), Date(x.DateSortie), x.NumDossier, x.Service, Montant(x.TmPaye), Montant(ReglesFactures.TpCompte(x)), Montant(x.TmContractuel)],
                    };
                    var n = numero;
                    for (var i = 0; i < valeurs.Length; i++)
                    {
                        var cellule = table.Cell().Element(c => CelluleLigne(c, n));
                        if (montants[i]) cellule.AlignRight().Text(valeurs[i]); else cellule.Text(valeurs[i]);
                    }
                }
            });

            colonne.Item().PaddingTop(8).Text(t =>
            {
                t.Span($"{dossiers.Count} patient(s)").Bold();
                if (type == DocumentFacture.ListeGenerale)
                    t.Span($" · total subvention (TP) : {Montant(dossiers.Sum(ReglesFactures.TpCompte))}").Bold();
            });
            if (dossiers.Count == 0) colonne.Item().PaddingTop(4).Text("Aucun dossier dans cette liste.").Italic();
            colonne.Item().PaddingTop(30).ShowEntire().Element(c => Signatures(c, ("Le médecin directeur", d.Facture.Mdh)));
        });
    }

    private static void ProcesVerbal(IContainer conteneur, DonneesPdfFacture d)
    {
        var lignes = SyntheseFactures.CalculerPv(d.Facture.Dossiers);
        conteneur.Column(colonne =>
        {
            colonne.Item().Table(table =>
            {
                table.ColumnsDefinition(c => { c.RelativeColumn(3); c.RelativeColumn(1); c.RelativeColumn(1); c.RelativeColumn(1); c.RelativeColumn(4); });
                table.Header(h => { foreach (var t in new[] { "Service", "Quantité déclarée", "Quantité validée", "Écart", "Raisons de rejet" }) h.Cell().Element(CelluleTitre).Text(t); });
                var numero = 0;
                foreach (var l in lignes)
                {
                    var n = ++numero;
                    table.Cell().Element(c => CelluleLigne(c, n)).Text(l.Service);
                    table.Cell().Element(c => CelluleLigne(c, n)).AlignRight().Text(l.Declares.ToString());
                    table.Cell().Element(c => CelluleLigne(c, n)).AlignRight().Text(l.Valides.ToString());
                    table.Cell().Element(c => CelluleLigne(c, n)).AlignRight().Text(l.Ecart.ToString());
                    table.Cell().Element(c => CelluleLigne(c, n)).Text(l.RaisonsRejet);
                }
                table.Cell().Element(CelluleTotal).Text("Total");
                table.Cell().Element(CelluleTotal).AlignRight().Text(lignes.Sum(l => l.Declares).ToString());
                table.Cell().Element(CelluleTotal).AlignRight().Text(lignes.Sum(l => l.Valides).ToString());
                table.Cell().Element(CelluleTotal).AlignRight().Text(lignes.Sum(l => l.Ecart).ToString());
                table.Cell().Element(CelluleTotal).Text("");
            });
            colonne.Item().PaddingTop(30).ShowEntire().Element(c => Signatures(c,
                ("Le vérificateur", d.Facture.NomVerificateur), ("Le médecin directeur", d.Facture.Mdh)));
        });
    }

    private static void FacturePdf(IContainer conteneur, DonneesPdfFacture d)
    {
        var lignes = SyntheseFactures.CalculerFacture(d.Facture.Dossiers);
        var m = d.Montants;
        conteneur.Column(colonne =>
        {
            colonne.Item().Table(table =>
            {
                table.ColumnsDefinition(c => { c.RelativeColumn(4); c.RelativeColumn(1); c.RelativeColumn(2); c.RelativeColumn(2); });
                table.Header(h => { foreach (var t in new[] { "Service", "Quantité validée", "TP unitaire", "Montant" }) h.Cell().Element(CelluleTitre).Text(t); });
                var numero = 0;
                foreach (var l in lignes)
                {
                    var n = ++numero;
                    table.Cell().Element(c => CelluleLigne(c, n)).Text(l.Service);
                    table.Cell().Element(c => CelluleLigne(c, n)).AlignRight().Text(l.Quantite.ToString());
                    table.Cell().Element(c => CelluleLigne(c, n)).AlignRight().Text(Montant(l.Tp));
                    table.Cell().Element(c => CelluleLigne(c, n)).AlignRight().Text(Montant(l.Montant));
                }
                // Récapitulatif : total validé + fonds d'équité − avance = solde à payer
                void Recap(string libelle, string valeur, Func<IContainer, IContainer> style)
                {
                    table.Cell().ColumnSpan(3).Element(style).Text(libelle);
                    table.Cell().Element(style).AlignRight().Text(valeur);
                }
                Recap("Total validé", Montant(m.TotalValide), CelluleTotal);
                Recap($"Fonds d'équité ({m.TauxFondsEquite.ToString("0.##", Fr)} %)", Montant(m.FondsEquite), CelluleRecap);
                if (m.AvancePayee > 0) Recap("Avance déjà payée", "− " + Montant(m.AvancePayee), CelluleRecap);
                Recap("Solde à payer", Montant(m.Solde), CelluleTotal);
            });
            colonne.Item().PaddingTop(10).Text(t =>
            {
                t.Span("Arrêtée à la somme de : ").SemiBold();
                t.Span(NombreEnLettres.Convertir(m.Solde) + ".");
            });
            colonne.Item().PaddingTop(20).ShowEntire().Element(c => Signatures(c,
                (d.Structure ?? "L'hôpital", d.Facture.Mdh), ("Le Médecin Chef de Zone", null),
                ("Le Directeur", null), ("Le Responsable financier", null)));
        });
    }

    /// <summary>Un bloc par signataire, côte à côte : titre, nom, puis la place pour la date et la signature.</summary>
    private static void Signatures(IContainer conteneur, params (string Titre, string? Nom)[] signataires) =>
        conteneur.Row(ligne =>
        {
            foreach (var (titre, nom) in signataires)
                ligne.RelativeItem().Column(c =>
                {
                    c.Item().Text(titre).SemiBold();
                    c.Item().Text(nom ?? "");
                    c.Item().PaddingTop(6).Text("Date :");
                    c.Item().PaddingTop(20).Text("Signature :");
                });
        });

    private static IContainer CelluleTitre(IContainer c) =>
        c.Background(Bleu).Padding(3).DefaultTextStyle(t => t.FontColor(Colors.White).SemiBold());

    private static IContainer CelluleLigne(IContainer c, int numero) =>
        c.Background(numero % 2 == 0 ? GrisClair : Colors.White).BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(3);

    private static IContainer CelluleRecap(IContainer c) =>
        c.BorderTop(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(3).DefaultTextStyle(t => t.SemiBold());

    private static IContainer CelluleTotal(IContainer c) =>
        c.BorderTop(1).BorderColor(Bleu).Padding(3).DefaultTextStyle(t => t.Bold());

    private static string Date(DateTime date) => date.ToString("dd/MM/yyyy", Fr);
    private static string Montant(decimal montant) => montant.ToString("#,##0.##", Fr);

    private static string Mois(string periode) =>
        DateTime.TryParseExact(periode, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var mois)
            ? Fr.TextInfo.ToTitleCase(mois.ToString("MMMM yyyy", Fr)) : periode;
}
