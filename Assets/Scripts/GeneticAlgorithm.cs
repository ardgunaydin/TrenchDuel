using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Genetic algorithm that evolves the AI personality (the thresholds of the decision tree).
// SOURCE: Al_Gen_ENG.ipynb -> fitness, create_individual, crossover, mutate, log + the main loop
// Same steps as the teacher's code:
//   1) create POP_SIZE individuals (create_individual)
//   2) every generation: sort by fitness, copy the best 5 unchanged (elitism)
//   3) choose 2 parents from the best 10 -> crossover (one point) -> mutate
//   4) repeat GENERATIONS times, keep the best
// Differences: genes are real numbers 0..1 instead of bits 0/1, mutation adds a small random number
// instead of 1 - gene, and fitness = results of matches against the default AI instead of sum(individual).
//
// Use: put this on an empty GameObject, drag the Arena into the field, DISABLE the GameManager object, press Play.
public class GeneticAlgorithm : MonoBehaviour
{
    // Parameters (the teacher's names)
    public const int POP_SIZE = 20;
    public const int GEN_LENGTH = 3;
    public const float MUTATION_RATE = 0.2f;
    public const int GENERATIONS = 10;
    public const int MATCHES = 50;                // matches per fitness (fewer = more luck)

    public Arena arena;

    string OUTPUT_FILE, BEST_FILE;
    System.Random random = new System.Random(1);  // the GA's own random numbers (the matches reset Unity's Random)
    Dictionary<string, float> fitnessCache = new Dictionary<string, float>();
    Tank[] tanks;
    string status = "Starting...";

    // Genes -> personality. Every gene is 0..1, decode() turns it into a game value.
    //   gene 0: low_hp    20..60   (HP below this is "low")
    //   gene 1: near_dist 3..10    (closer than this is "near")
    //   gene 2: keep_dist 2..14    (distance it keeps when approaching)
    public static Personality decode(float[] individual)
    {
        return new Personality
        {
            low_hp = Mathf.RoundToInt(20 + 40 * individual[0]),
            near_dist = Mathf.RoundToInt(3 + 7 * individual[1]),
            keep_dist = Mathf.RoundToInt(2 + 12 * individual[2])
        };
    }

    // Logging function (prints + saves to file)
    void log(string message)
    {
        Debug.Log(message);
        System.IO.File.AppendAllText(OUTPUT_FILE, message + "\n");
    }

    // Fitness function: MATCHES matches against the default personality.
    // A win is worth 100, the HP difference fine-tunes it. Cached, so elites are not played again.
    float fitness(float[] individual)
    {
        string key = fmt(individual);
        if (!fitnessCache.ContainsKey(key))
        {
            var me = new AIController { p = decode(individual) };
            var opponent = new AIController();                    // default personality
            float total = 0;
            for (int m = 0; m < MATCHES; m++)
            {
                int win = Simulator.play_match(arena, tanks, me, opponent, m, out int diff);
                total += 100 * win + diff;
            }
            fitnessCache[key] = total / MATCHES;
        }
        return fitnessCache[key];
    }

    // Population initialization
    float[] create_individual()
    {
        var ind = new float[GEN_LENGTH];
        for (int i = 0; i < GEN_LENGTH; i++) ind[i] = (float)random.NextDouble();
        return ind;
    }

    float[] crossover(float[] parent1, float[] parent2)
    {
        int point = random.Next(1, GEN_LENGTH);                   // 1 .. GEN_LENGTH-1
        var child = new float[GEN_LENGTH];
        for (int i = 0; i < GEN_LENGTH; i++) child[i] = i < point ? parent1[i] : parent2[i];
        log($"   Crossover at point {point}: {fmt(parent1)} + {fmt(parent2)} -> {fmt(child)}");
        return child;
    }

    float[] mutate(float[] individual)
    {
        for (int i = 0; i < GEN_LENGTH; i++)
            if (random.NextDouble() < MUTATION_RATE)
            {
                float change = (float)(random.NextDouble() * 0.4 - 0.2);          // -0.2 .. +0.2
                individual[i] = Mathf.Clamp(individual[i] + change, 0f, 1f);
                log($"     Gene mutation at index {i}: new gene = {individual[i]:0.00}");
            }
        return individual;
    }

    static string fmt(float[] ind) => $"[{ind[0]:0.00}, {ind[1]:0.00}, {ind[2]:0.00}]";

    void Start()
    {
        OUTPUT_FILE = Application.dataPath + "/../ga_results.txt";          // project folder, outside Assets
        BEST_FILE = Application.dataPath + "/Resources/best_personality.json";
        tanks = new Tank[2];
        for (int i = 0; i < 2; i++) tanks[i] = new GameObject("SimTank" + i).AddComponent<Tank>();
        StartCoroutine(Evolve());
    }

    // Main algorithm. A coroutine: after each fitness we wait one frame, so Unity does not freeze.
    IEnumerator Evolve()
    {
        System.IO.File.WriteAllText(OUTPUT_FILE, "");                       // clear the file at the beginning
        log(" Initializing population...");
        var population = new List<float[]>();
        for (int i = 0; i < POP_SIZE; i++) population.Add(create_individual());
        for (int i = 0; i < population.Count; i++)
        {
            status = $"Initial population: individual {i + 1}/{POP_SIZE}";
            yield return null;
            log($" Individual {i + 1}: {fmt(population[i])} | Fitness: {fitness(population[i]):0.0}");
        }

        // Main generation loop
        for (int generation = 1; generation <= GENERATIONS; generation++)
        {
            log($"\n===  Generation {generation} ===");
            population.Sort((a, b) => fitness(b).CompareTo(fitness(a)));     // best first

            float[] best = population[0];
            float avg_fit = 0;
            foreach (var ind in population) avg_fit += fitness(ind);
            avg_fit /= population.Count;
            log($"  Best individual: {fmt(best)} ({decode(best)}) | Fitness: {fitness(best):0.0}");
            log($"  Average fitness: {avg_fit:0.00}");

            var next_gen = population.GetRange(0, 5);
            log("  Carrying elite to the next generation");

            while (next_gen.Count < POP_SIZE)
            {
                // random.sample(population[:10], 2): two DIFFERENT parents from the best 10
                int i1 = random.Next(10), i2 = random.Next(9);
                if (i2 >= i1) i2++;
                float[] parent1 = population[i1], parent2 = population[i2];
                log($"  Selected parents: {fmt(parent1)} and {fmt(parent2)}");
                float[] child = crossover(parent1, parent2);
                child = mutate(child);
                next_gen.Add(child);
                status = $"Generation {generation}/{GENERATIONS}: child {next_gen.Count}/{POP_SIZE}   best so far {fitness(best):0.0}";
                yield return null;
                log($"   Offspring after mutation: {fmt(child)} | Fitness: {fitness(child):0.0}");
            }
            population = next_gen;
        }

        // Final result
        float[] winner = population[0];
        foreach (var ind in population) if (fitness(ind) > fitness(winner)) winner = ind;
        log("\n ALGORITHM FINISHED ");
        log($"Best individual: {fmt(winner)} -> {decode(winner)} | Fitness: {fitness(winner):0.0}");

        System.IO.Directory.CreateDirectory(Application.dataPath + "/Resources");
        System.IO.File.WriteAllText(BEST_FILE, JsonUtility.ToJson(decode(winner)));
        log($"\n Results saved in file: {OUTPUT_FILE}");
        log($" Best personality saved in: {BEST_FILE}");
        status = $"FINISHED. Best: {decode(winner)}  fitness {fitness(winner):0.0}";

        Random.InitState(System.Environment.TickCount);                    // random again for normal play
        MazeGenerator.random = new System.Random();
    }

    void OnGUI()
    {
        GUI.skin.label.fontSize = 18;
        GUI.Box(new Rect(5, 5, 820, 40), "");
        GUI.Label(new Rect(15, 12, 800, 30), "Genetic algorithm  |  " + status);
    }
}