using UnityEngine;

// The AI personality: thresholds used by the decision tree.
// The genetic algorithm (GeneticAlgorithm.cs) searches for the best values
// and saves them to Assets/Resources/best_personality.json.
[System.Serializable]
public class Personality
{
    public int low_hp = 35;      // my HP at or below this counts as "low"
    public int near_dist = 6;    // closer than this (in cells) counts as "near"
    public int keep_dist = 6;    // distance the AI tries to keep when it approaches

    public override string ToString() => $"low_hp={low_hp}, near_dist={near_dist}, keep_dist={keep_dist}";

    // The personality found by the genetic algorithm, or the default one if the file does not exist.
    public static Personality LoadBest()
    {
        TextAsset file = Resources.Load<TextAsset>("best_personality");
        if (file == null) return new Personality();
        return JsonUtility.FromJson<Personality>(file.text);
    }
}