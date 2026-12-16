using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace Fass.Components.Saisie;

/// <summary>
/// Base commune de tous les champs de saisie EUPFASS (FassInputText, FassInputNumber, FassInputDate…),
/// reprise de UiInputBase de la bibliothèque WaesesUI et habillée avec le style EUPFASS.
///
/// Elle hérite de InputBase&lt;TValue&gt; de Microsoft, qui gère déjà :
///   - la conversion texte ⇄ valeur (CurrentValueAsString),
///   - le lien avec un EditForm (EditContext) et ses classes valid / invalid / modified.
///
/// Elle ajoute :
///   - libellé, astérisque (paramètre Required ou attribut [Required] du modèle), texte d'aide ;
///   - le message d'erreur sous le champ (validation du formulaire, règle Validation, ErrorMessage) ;
///   - les attributs d'accessibilité (aria-invalid, aria-describedby, aria-required) ;
///   - la saisie immédiate (Immediate) avec un délai optionnel (DebounceInterval).
///
/// Elle marche aussi hors d'un EditForm (barre de filtres) : Microsoft l'autorise depuis .NET 8.
/// </summary>
/// <typeparam name="TValue">Type de la valeur saisie (string, int, decimal, DateTime, Guid?, enum…).</typeparam>
public abstract class FassInputBase<TValue> : InputBase<TValue>
{
    private readonly string _idAutomatique = "fass-" + Guid.NewGuid().ToString("N")[..8];
    private ValidationMessageStore? _store;
    private EditContext? _contexteAbonne;
    private string? _erreurConversion;
    private bool _valeurInitialeLue;
    private bool _touche;
    private TValue? _valeurInitiale;
    private CancellationTokenSource? _attente;

    /// <summary>Identifiant HTML du champ (généré automatiquement si absent) ; relie le libellé au champ.</summary>
    [Parameter] public string? Id { get; set; }

    /// <summary>Libellé affiché au-dessus du champ. Sans libellé, aide ni erreur possible, seul le champ est affiché.</summary>
    [Parameter] public string? Label { get; set; }

    /// <summary>Petit texte d'aide sous le champ, remplacé par le message d'erreur quand il y en a un.</summary>
    [Parameter] public string? HelpText { get; set; }

    /// <summary>Message d'erreur imposé par la page (en plus de ceux de la validation).</summary>
    [Parameter] public string? ErrorMessage { get; set; }

    /// <summary>Force l'aspect « en erreur » (bordure rouge), avec ou sans message.</summary>
    [Parameter] public bool Error { get; set; }

    /// <summary>Ajoute l'astérisque rouge. Un attribut [Required] sur la propriété liée a le même effet.</summary>
    [Parameter] public bool Required { get; set; }

    /// <summary>Désactive le champ.</summary>
    [Parameter] public bool Disabled { get; set; }

    /// <summary>Champ lisible mais non modifiable.</summary>
    [Parameter] public bool ReadOnly { get; set; }

    /// <summary>Classes CSS ajoutées au champ lui-même (en plus de "form-control").</summary>
    [Parameter] public string? Class { get; set; }

    /// <summary>Classes CSS ajoutées au bloc qui contient le libellé, le champ et les messages.</summary>
    [Parameter] public string? ContainerClass { get; set; }

    /// <summary>
    /// Règle de validation de la page : renvoie le message d'erreur, ou null si la valeur est bonne.
    /// Exemple : Validation="@(v => v?.Length &lt; 3 ? "3 caractères minimum" : null)".
    /// Dans un EditForm elle s'ajoute aux attributs du modèle ; seule, elle s'applique dès la première modification.
    /// </summary>
    [Parameter] public Func<TValue?, string?>? Validation { get; set; }

    /// <summary>Vrai : la valeur est mise à jour à chaque frappe (recherche en direct). Faux (défaut) : quand on quitte le champ.</summary>
    [Parameter] public bool Immediate { get; set; }

    /// <summary>Avec Immediate : attend ce délai (en ms) sans frappe avant de mettre à jour la valeur. 0 = aucun délai.</summary>
    [Parameter] public int DebounceInterval { get; set; }

    /// <summary>Identifiant réellement utilisé par le champ.</summary>
    protected string IdChamp => string.IsNullOrWhiteSpace(Id) ? _idAutomatique : Id;

    protected string IdErreur => $"{IdChamp}-erreur";
    protected string IdAide => $"{IdChamp}-aide";

    /// <summary>Classe CSS de base du contrôle (form-control pour les champs, form-check-input pour la case à cocher).</summary>
    protected virtual string ClasseDeBase => "form-control";

    /// <summary>Classes du contrôle : base + état de validation Microsoft (valid/invalid/modified) + classes de la page.</summary>
    protected string ClasseChamp
    {
        get
        {
            var classes = $"{ClasseDeBase} {CssClass}";
            if (HasError && !classes.Contains("invalid", StringComparison.Ordinal)) classes += " invalid";
            if (!string.IsNullOrWhiteSpace(Class)) classes += " " + Class;
            return classes.Trim();
        }
    }

    protected bool HasError => Error || GetErrors().Any();
    protected string? AriaInvalid => HasError ? "true" : null;
    protected string? AriaRequired => IsRequired ? "true" : null;
    protected string? DescribedBy => HasError && GetErrors().Any() ? IdErreur : (!string.IsNullOrEmpty(HelpText) ? IdAide : null);
    protected bool IsRequired => Required || EstRequisParAttribut();

    /// <summary>Le bloc fass-field n'est rendu que s'il apporte quelque chose (libellé, aide ou message d'erreur possible).</summary>
    protected bool AvecEnveloppe =>
        !string.IsNullOrEmpty(Label) || !string.IsNullOrEmpty(HelpText) || !string.IsNullOrEmpty(ErrorMessage)
        || Validation is not null || EditContext is not null || !string.IsNullOrEmpty(_erreurConversion);

    /// <summary>Toutes les erreurs du champ : imposée, puis validation du formulaire (ou règle Validation hors formulaire).</summary>
    protected IEnumerable<string> GetErrors()
    {
        if (!string.IsNullOrEmpty(ErrorMessage))
        {
            yield return ErrorMessage;
        }

        if (EditContext is not null)
        {
            foreach (var message in EditContext.GetValidationMessages(FieldIdentifier))
            {
                yield return message;
            }
        }
        else if (!string.IsNullOrEmpty(_erreurConversion))
        {
            yield return _erreurConversion;
        }
        else if (Validation is not null && _touche)
        {
            var message = Validation(CurrentValue);
            if (!string.IsNullOrEmpty(message))
            {
                yield return message;
            }
        }
    }

    protected string? PremiereErreur => HasError ? GetErrors().FirstOrDefault() : null;

    /// <summary>Vrai si la propriété liée porte [Required] (affiche l'astérisque).</summary>
    private bool EstRequisParAttribut() =>
        ValueExpression?.Body is MemberExpression membre
        && membre.Member.GetCustomAttributes(typeof(RequiredAttribute), true).Length > 0;

    /// <summary>
    /// Microsoft exige une ValueExpression (fournie par @bind-Value). Quand la page écrit seulement
    /// Value="..." ValueChanged="...", on en fournit une qui désigne la propriété Value du composant.
    ///
    /// Elle doit aussi être « lisible » par Microsoft (FieldIdentifier.Create). Ce n'est pas le cas d'un
    /// dictionnaire indexé dans une boucle, par exemple @bind-Value="_commentaires[d.Id]" avec une clé Guid :
    /// .NET lève alors « Unable to evaluate index expressions of type 'PropertyExpression' » et l'écran plante.
    /// Dans ce cas on remplace l'expression par () => Value : la liaison (lecture + écriture) marche
    /// toujours, seule la validation EditForm par attribut est perdue pour ce champ (inutile ici).
    /// </summary>
    public override Task SetParametersAsync(ParameterView parameters)
    {
        if (!parameters.TryGetValue<Expression<Func<TValue>>>(nameof(ValueExpression), out var expression))
        {
            ValueExpression ??= () => Value!;
        }
        else if (!EstLisibleParMicrosoft(expression))
        {
            var valeurs = parameters.ToDictionary().ToDictionary(p => p.Key, p => p.Value);
            valeurs[nameof(ValueExpression)] = (Expression<Func<TValue>>)(() => Value!);
            parameters = ParameterView.FromDictionary(valeurs!);
        }
        return base.SetParametersAsync(parameters);
    }

    /// <summary>
    /// Vrai si Microsoft sait tirer de l'expression le champ lié (ce qu'il fait dans InputBase).
    /// Seules les expressions avec un index ([...]) sont testées : les autres (_saisie.Nom, _filtre…) passent toujours.
    /// </summary>
    private static bool EstLisibleParMicrosoft(Expression<Func<TValue>> expression)
    {
        if (expression.Body is not (MethodCallExpression or IndexExpression or BinaryExpression { NodeType: ExpressionType.ArrayIndex }))
            return true;
        try
        {
            FieldIdentifier.Create(expression);
            return true;
        }
        catch (Exception e) when (e is InvalidOperationException or ArgumentException)
        {
            return false;
        }
    }

    protected override void OnInitialized()
    {
        base.OnInitialized();
        if (EditContext is not null)
        {
            // La règle Validation participe à la validation du formulaire (bouton Enregistrer, Validate())
            _contexteAbonne = EditContext;
            _store = new ValidationMessageStore(EditContext);
            EditContext.OnValidationRequested += SurDemandeValidation;
            EditContext.OnFieldChanged += SurChampModifie;
        }
    }

    protected override void OnParametersSet()
    {
        base.OnParametersSet();
        if (!_valeurInitialeLue)
        {
            _valeurInitiale = Value;
            _valeurInitialeLue = true;
        }
        else if (!EqualityComparer<TValue?>.Default.Equals(Value, _valeurInitiale))
        {
            _touche = true;
        }
    }

    private void SurDemandeValidation(object? sender, ValidationRequestedEventArgs e) => Valider();

    private void SurChampModifie(object? sender, FieldChangedEventArgs e)
    {
        if (e.FieldIdentifier.Equals(FieldIdentifier))
        {
            Valider();
        }
    }

    private void Valider()
    {
        if (_store is null || EditContext is null || Validation is null) return;

        _store.Clear(FieldIdentifier);
        var message = Validation(CurrentValue);
        if (!string.IsNullOrEmpty(message))
        {
            _store.Add(FieldIdentifier, message);
        }
        EditContext.NotifyValidationStateChanged();
    }

    /// <summary>
    /// Traite une saisie texte : <paramref name="frappe"/> = vrai pour l'événement "input" (chaque touche),
    /// faux pour "change" (on quitte le champ). Applique Immediate et DebounceInterval.
    /// </summary>
    protected async Task TraiterSaisieAsync(string? texte, bool frappe)
    {
        _attente?.Cancel();
        _attente?.Dispose();
        _attente = null;

        if (frappe)
        {
            if (!Immediate) return;

            if (DebounceInterval > 0)
            {
                var attente = _attente = new CancellationTokenSource();
                try
                {
                    await Task.Delay(DebounceInterval, attente.Token);
                }
                catch (TaskCanceledException)
                {
                    return;
                }
            }
        }

        AppliquerTexte(texte);
    }

    /// <summary>
    /// Envoie le texte saisi à Microsoft (conversion + mise à jour de la valeur).
    /// Hors EditForm, Microsoft ne garde pas l'erreur de conversion (« abc » dans un nombre) :
    /// on la mémorise ici pour l'afficher sous le champ.
    /// </summary>
    protected void AppliquerTexte(string? texte)
    {
        _touche = true;
        if (EditContext is null)
        {
            _erreurConversion = TryParseValueFromString(texte, out _, out var erreur) ? null : erreur;
        }
        CurrentValueAsString = texte;
    }

    /// <summary>Change la valeur depuis le code du composant (bouton effacer, calendrier…).</summary>
    protected void AppliquerValeur(TValue? valeur)
    {
        _touche = true;
        _erreurConversion = null;
        CurrentValue = valeur;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            // Peut être appelé deux fois (composants qui ont aussi un DisposeAsync) : tout est remis à null
            _attente?.Cancel();
            _attente?.Dispose();
            _attente = null;
            if (_contexteAbonne is not null)
            {
                _contexteAbonne.OnValidationRequested -= SurDemandeValidation;
                _contexteAbonne.OnFieldChanged -= SurChampModifie;
                _contexteAbonne = null;
            }
        }
        base.Dispose(disposing);
    }
}
