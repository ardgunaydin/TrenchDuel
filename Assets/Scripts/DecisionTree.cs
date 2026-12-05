using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

// A node of the decision tree: either a leaf (decision) or a test on one attribute.
public class TreeNode
{
    public string decision;                                       // leaf: "attack", "approach", "hide", "repair"
    public string attr;                                           // node: attribute tested here
    public float entropy;                                         // E_attr(P) when this node was chosen
    public Dictionary<string, TreeNode> branches = new Dictionary<string, TreeNode>();
    public bool IsLeaf => decision != null;
}

// SOURCE: decision_tree.pdf
// - Rule base: every row is "IF attr1 IS a AND ... THEN decision IS d"
// - Entropy of the rule set P for attribute t:
//     E_t(P) = sum_r |P_tr|/|P| * sum_d ( -|P_trd|/|P_tr| * log2(|P_trd|/|P_tr|) ),   0*log2(0) = 0
// - The attribute with the SMALLEST entropy becomes the node; split the rules by its values
//   and repeat recursively for every subset.
public static class DecisionTree
{
    public static readonly string[] ACTIONS = { "attack", "approach", "hide", "repair" };

    // Attributes and their possible values (like attribut1 = {a, b, c} in the PDF).
    public static readonly Dictionary<string, string[]> ATTRIBUTES = new Dictionary<string, string[]>
    {
        { "my_hp",        new[] { "low", "mid", "high" } },
        { "enemy_hp",     new[] { "low", "high" } },
        { "dist",         new[] { "near", "mid", "far" } },
        { "line_of_fire", new[] { "true", "false" } },
        { "can_repair",   new[] { "true", "false" } },
    };

    // Turns the game state into attribute values. The thresholds are the AI personality (genetic algorithm).
    public static Dictionary<string, string> features(Tank me, Tank enemy, bool has_line_of_fire, int dist, Personality p)
    {
        return new Dictionary<string, string>
        {
            { "my_hp",        me.hp <= p.low_hp ? "low" : (me.hp <= 70 ? "mid" : "high") },
            { "enemy_hp",     enemy.hp <= 35 ? "low" : "high" },
            { "dist",         dist <= p.near_dist ? "near" : (dist <= p.near_dist * 2 ? "mid" : "far") },
            { "line_of_fire", has_line_of_fire ? "true" : "false" },
            { "can_repair",   me.repairs > 0 ? "true" : "false" },
        };
    }

    // Expert rule: fills the THEN column of the rule base.
    public static string rule_based_action(Dictionary<string, string> f)
    {
        if (f["my_hp"] == "low" && f["can_repair"] == "true" && f["enemy_hp"] == "high") return "repair";
        if (f["line_of_fire"] == "true") return "attack";
        if (f["my_hp"] == "low") return "hide";
        if (f["my_hp"] == "mid" && f["dist"] == "near" && f["enemy_hp"] == "high") return "hide";
        return "approach";
    }

    // Rule base like the table in the PDF: every combination of attribute values + its decision.
    // 3 * 2 * 3 * 2 * 2 = 72 rules.
    public static List<Dictionary<string, string>> make_rule_base()
    {
        var rules = new List<Dictionary<string, string>> { new Dictionary<string, string>() };
        foreach (var kv in ATTRIBUTES)
        {
            var next = new List<Dictionary<string, string>>();
            foreach (var partial in rules)
                foreach (string value in kv.Value)
                {
                    var r = new Dictionary<string, string>(partial);
                    r[kv.Key] = value;
                    next.Add(r);
                }
            rules = next;
        }
        foreach (var r in rules) r["decision"] = rule_based_action(r);
        return rules;
    }

    // SOURCE: decision_tree.pdf -> E_t(P), the entropy of rule set P for attribute t
    public static float entropy(List<Dictionary<string, string>> P, string t)
    {
        float total = P.Count;
        float E = 0f;
        foreach (string r in P.Select(rule => rule[t]).Distinct())               // r in R_t
        {
            var P_tr = P.Where(rule => rule[t] == r).ToList();
            float inner = 0f;
            foreach (string d in P_tr.Select(rule => rule["decision"]).Distinct())  // d in C
            {
                float p = P_tr.Count(rule => rule["decision"] == d) / (float)P_tr.Count;
                if (p > 0) inner += -p * Mathf.Log(p, 2);                        // 0*log2(0) = 0
            }
            E += P_tr.Count / total * inner;
        }
        return E;
    }

    // SOURCE: decision_tree.pdf -> recursive function that builds the optimal tree
    public static TreeNode build_tree(List<Dictionary<string, string>> P, List<string> attributes)
    {
        var decisions = P.Select(rule => rule["decision"]).ToList();
        string majority = decisions.GroupBy(d => d).OrderByDescending(g => g.Count()).First().Key;
        if (decisions.Distinct().Count() == 1) return new TreeNode { decision = decisions[0] };  // all the same -> leaf
        if (attributes.Count == 0) return new TreeNode { decision = majority };                 // no attributes left

        string best = null;
        float bestE = float.MaxValue;
        foreach (string t in attributes)
        {
            float e = entropy(P, t);
            if (e < bestE) { bestE = e; best = t; }                          // SMALLEST entropy = node
        }
        var rest = attributes.Where(t => t != best).ToList();
        var node = new TreeNode { attr = best, entropy = bestE };
        foreach (string r in ATTRIBUTES[best])
        {
            var P_r = P.Where(rule => rule[best] == r).ToList();
            node.branches[r] = P_r.Count > 0 ? build_tree(P_r, rest) : new TreeNode { decision = majority };
        }
        return node;
    }

    // Walk from the root to a leaf.
    public static string classify(TreeNode tree, Dictionary<string, string> f)
    {
        while (!tree.IsLeaf) tree = tree.branches[f[tree.attr]];
        return tree.decision;
    }

    static TreeNode _tree;

    public static TreeNode GetTree()
    {
        if (_tree == null) _tree = build_tree(make_rule_base(), ATTRIBUTES.Keys.ToList());
        return _tree;
    }

    public static string choose_action(Dictionary<string, string> f) => classify(GetTree(), f);

    // Text version of the tree and the entropies, written to the Console (useful for the report/exam).
    public static string Describe()
    {
        var P = make_rule_base();
        var sb = new StringBuilder();
        sb.AppendLine($"Rule base: {P.Count} rules");
        foreach (string t in ATTRIBUTES.Keys) sb.AppendLine($"  E_{t}(P) = {entropy(P, t):0.000}");
        Print(GetTree(), "", sb);
        return sb.ToString();
    }

    static void Print(TreeNode n, string indent, StringBuilder sb)
    {
        if (n.IsLeaf) { sb.AppendLine(indent + "-> " + n.decision); return; }
        foreach (var kv in n.branches)
        {
            sb.AppendLine($"{indent}{n.attr} = {kv.Key}   (E={n.entropy:0.000})");
            Print(kv.Value, indent + "    ", sb);
        }
    }
}