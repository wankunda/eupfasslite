using Eupfass.Domaine.Prestations.Enquetes;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Eupfass.Poste.Modules.Prestations;

/// <summary>
/// Les fiches d'enquête à imprimer : une fiche par page, avec l'identité du patient (pour le retrouver)
/// puis chaque question et des cases à cocher. L'enquêteur remplit la fiche sur le terrain ; on saisit ensuite ses réponses.
/// </summary>
public static class PdfFichesEnquete
{
    static PdfFichesEnquete()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public static byte[] Generer(DetailEchantillon d, IEnumerable<FicheEnquete> fiches) =>
        Document.Create(document =>
        {
            foreach (var fiche in fiches)
                document.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.Margin(1.5f, Unit.Centimetre);
                    page.DefaultTextStyle(t => t.FontSize(10));
                    page.Header().Column(c =>
                    {
                        c.Item().Text($"Enquête communautaire · {d.Questionnaire.Intitule}").FontSize(13).Bold().FontColor("#1D4ED8");
                        c.Item().Text($"Fiche {fiche.Numero} · {d.Structure} · {d.Echantillon.Periode} · dossier {fiche.NumDossier}");
                        if (d.Enqueteur is not null) c.Item().Text($"Enquêteur : {d.Enqueteur}");
                    });
                    page.Content().PaddingTop(10).Column(c =>
                    {
                        c.Item().Background("#F2F4F7").Padding(6).Column(i =>
                        {
                            i.Item().Text("Patient").Bold();
                            i.Item().Text($"Nom : {fiche.NomPatient}    Sexe : {fiche.Sexe}    " +
                                (fiche.DateNaissance is { } n ? $"Né(e) le {n:dd/MM/yyyy}" : $"Âge estimé : {fiche.AgeEstime} ans"));
                            i.Item().Text($"Adresse : {fiche.Adresse}" + (fiche.Repere is null ? "" : $" (repère : {fiche.Repere})"));
                            if (fiche.Telephone is not null) i.Item().Text($"Téléphone : {fiche.Telephone}");
                        });
                        c.Item().PaddingTop(6).Text("Date de l'entretien : ____ / ____ / ________");

                        string? section = null;
                        var numero = 0;
                        foreach (var q in d.Questions)
                        {
                            if (q.Section != section && q.Section is not null)
                                c.Item().PaddingTop(10).Text(q.Section).Bold().FontSize(11);
                            section = q.Section;
                            numero++;
                            c.Item().PaddingTop(6).Text($"{numero}. {q.Libelle}{(q.Obligatoire ? " *" : "")}").SemiBold();
                            if (q.Aide is not null) c.Item().Text(q.Aide).Italic().FontColor("#56627A");
                            var reponse = q.Type switch
                            {
                                TypeQuestion.OuiNon => "☐ Oui     ☐ Non",
                                TypeQuestion.ChoixUnique or TypeQuestion.ChoixMultiple => string.Join("     ", q.LesOptions.Select(o => "☐ " + o)),
                                TypeQuestion.Echelle => $"{q.LibelleMin} " + string.Join("  ", Enumerable.Range(q.EchelleMin ?? 0, (q.EchelleMax ?? 10) - (q.EchelleMin ?? 0) + 1).Select(v => $"☐ {v}")) + $" {q.LibelleMax}",
                                TypeQuestion.Date => "____ / ____ / ________",
                                TypeQuestion.Nombre => "______________",
                                _ => "____________________________________________________________\n____________________________________________________________",
                            };
                            c.Item().PaddingLeft(10).Text(reponse);
                        }
                    });
                    page.Footer().AlignCenter().Text(t =>
                    {
                        t.Span("EUPFASS Lite · fiche confidentielle · page ");
                        t.CurrentPageNumber();
                        t.Span(" / ");
                        t.TotalPages();
                    });
                });
        }).GeneratePdf();
}
