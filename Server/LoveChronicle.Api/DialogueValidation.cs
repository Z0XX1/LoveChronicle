namespace LoveChronicle.Api;

internal static class DialogueValidation
{
    public const string DefaultNext = "default";

    public static string Next(DialogueNode node, DialogueAnswer answer) => answer.NextNodeId == DefaultNext ? node.NextNodeId : answer.NextNodeId;

    public static string? Validate(AuthoredDialogue dialogue)
    {
        if (!Guid.TryParse(dialogue.Id, out _) || string.IsNullOrWhiteSpace(dialogue.Title) || dialogue.Title.Length > 100 ||
            dialogue.Nodes is null || dialogue.Nodes.Length is < 1 or > 200)
            return "Укажите название и от 1 до 200 реплик.";

        var nodes = new Dictionary<string, DialogueNode>(StringComparer.Ordinal);
        foreach (var node in dialogue.Nodes)
        {
            if (node is null || !Guid.TryParse(node.Id, out _) || !nodes.TryAdd(node.Id, node) ||
                node.Text is null || node.Text.Length > 500 || node.Emotion is < 1 or > 13 ||
                node.Answers is null || node.Answers.Length > 3 || node.Answers.Any(answer => answer is null ||
                    answer.Text is null || answer.Text.Length > 120 || answer.NextNodeId is null))
                return "Каждая реплика должна содержать текст, эмоцию и до трёх заполненных ответов.";
        }

        if (!dialogue.Published) return null;
        if (nodes.Values.Any(node => string.IsNullOrWhiteSpace(node.Text) || node.Answers.Any(answer => string.IsNullOrWhiteSpace(answer.Text))))
            return "Заполните текст всех реплик и вариантов ответа.";

        if (!nodes.ContainsKey(dialogue.StartNodeId ?? string.Empty)) return "Не выбрана начальная реплика.";
        var visiting = new HashSet<string>();
        var visited = new HashSet<string>();
        bool Visit(string? id)
        {
            if (id == string.Empty) return true;
            if (id is null || !nodes.TryGetValue(id, out var node) || visiting.Contains(id)) return false;
            if (visited.Contains(id)) return true;
            visiting.Add(id);
            if (node.Answers.Length == 0 && !Visit(node.NextNodeId)) return false;
            foreach (var answer in node.Answers)
                if (!Visit(Next(node, answer))) return false;
            visiting.Remove(id);
            visited.Add(id);
            return true;
        }
        if (!Visit(dialogue.StartNodeId)) return "Исправьте ссылки на реплики или циклические переходы.";
        if (visited.Count != nodes.Count) return "Некоторые реплики недоступны из начала диалога.";
        return null;
    }

    public static bool IsValidRun(AuthoredDialogue dialogue, DialogueRun run)
    {
        if (run.Choices is null || run.Choices.Length > dialogue.Nodes.Length || run.StepCount < 0 || run.StepCount > dialogue.Nodes.Length)
            return false;
        var nodes = dialogue.Nodes.ToDictionary(node => node.Id, StringComparer.Ordinal);
        var id = dialogue.StartNodeId;
        var choiceIndex = 0;
        for (var step = 0; step < run.StepCount; step++)
        {
            if (!nodes.TryGetValue(id, out var node)) return false;
            if (node.Answers.Length == 0) id = node.NextNodeId;
            else
            {
                if (choiceIndex >= run.Choices.Length) return false;
                var choice = run.Choices[choiceIndex++];
                if (choice is null || choice.NodeId != id || choice.AnswerIndex < 0 || choice.AnswerIndex >= node.Answers.Length)
                    return false;
                id = Next(node, node.Answers[choice.AnswerIndex]);
            }
        }
        return choiceIndex == run.Choices.Length && run.CurrentNodeId == id && run.Completed == (id == string.Empty);
    }
}
