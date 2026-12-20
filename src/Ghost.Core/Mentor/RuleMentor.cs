using Ghost.Core.Operations;

namespace Ghost.Core.Mentor;

/// <summary>
/// Deterministic offline mentor. Explains shell commands, and in Guided mode suggests the next kind of step
/// from what the operator has already done. It never gives an answer.
/// </summary>
public sealed class RuleMentor : IMentor
{
    private static readonly (string Command, string Explanation)[] Commands =
    {
        ("grep", "grep MOTIF [fichier] garde les lignes qui contiennent MOTIF. -i ignore la casse, -v inverse, -c compte, -n numérote, -o n'affiche que la partie trouvée, -E active les expressions régulières."),
        ("uniq", "uniq fusionne les lignes identiques voisines ; uniq -c ajoute le nombre devant chacune. Trie d'abord pour que les lignes égales soient voisines : sort | uniq -c."),
        ("sort", "sort trie les lignes. -n trie par nombre, -r inverse, -u retire les doublons. sort -rn après uniq -c met les plus fréquentes en premier."),
        ("cut", "cut -d ' ' -f 3 garde le troisième champ (séparé par des espaces) de chaque ligne. Plusieurs champs : -f 1,3 ou -f 2-4."),
        ("head", "head -n N affiche les N premières lignes ; tail -n N les N dernières."),
        ("tail", "tail -n N affiche les N dernières lignes ; head -n N les N premières."),
        ("wc", "wc -l compte les lignes. Avec grep, il répond aux questions « combien »."),
        ("find", "find CHEMIN -name 'MOTIF' -type f liste les fichiers correspondants sous CHEMIN."),
        ("ls", "ls -l affiche les droits, le propriétaire, le groupe et la taille de chaque élément."),
        ("cat", "cat fichier affiche tout le contenu d'un fichier. Pour un long journal, préfère head ou grep."),
        ("pipe", "Le | envoie la sortie d'une commande dans la suivante : cat fichier | grep x | wc -l.")
    };

    public Task<MentorReply> AskAsync(MentorContext context, CancellationToken cancellationToken = default)
    {
        var question = context.Question.ToLowerInvariant();
        var words = question.Split(question.Where(c => !char.IsAsciiLetterOrDigit(c)).Distinct().ToArray(),
            StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal);
        var explained = Commands.Where(c => words.Contains(c.Command) ||
                                            (c.Command == "pipe" && (question.Contains('|') || words.Contains("pipeline") || words.Contains("pipe"))))
            .Select(c => c.Explanation).ToArray();
        if (explained.Length > 0) return Reply(string.Join("\n", explained));

        if (context.Mode == OperationMode.Expert)
            return Reply("Mode Expert : je peux t'expliquer les commandes (demande-moi grep, sort, uniq, cut…), mais pas guider l'enquête.");

        var next = context.Objectives.FirstOrDefault(o => !o.Solved);
        if (next is null) return Reply("Toutes les preuves sont établies. Passe à la suite de la mission.");
        var commands = context.RecentCommands.Select(c => c.Command).ToArray();
        if (!commands.Any(c => c.Contains("brief", StringComparison.Ordinal)))
            return Reply("Commence par lire le mandat : cat brief.txt, puis objectives.");
        if (!commands.Any(c => c.Contains("/var/log", StringComparison.Ordinal) || c.Contains(".log", StringComparison.Ordinal)))
            return Reply("Les preuves sont dans les journaux. Regarde /var/log avec ls -l, puis lis les premières lignes avec head.");
        if (!commands.Any(c => c.Contains('|')))
            return Reply("Le journal est trop long pour être lu ligne à ligne. Filtre-le : grep un mot-clé, puis enchaîne d'autres commandes avec |.");
        if (next.WrongAttempts >= 2)
            return Reply($"Deux réponses à l'objectif {next.Id} n'ont pas été confirmées. Relis la ligne exacte d'où vient ta réponse et recopie la valeur telle que le journal l'écrit.");
        return Reply($"Prochain objectif : {next.Id}. {next.Prompt} Demande-toi quelles lignes le prouveraient, filtre jusqu'à n'avoir qu'elles, puis réponds.");
    }

    private static Task<MentorReply> Reply(string text) => Task.FromResult(new MentorReply(text, MentorSource.Rules));
}
