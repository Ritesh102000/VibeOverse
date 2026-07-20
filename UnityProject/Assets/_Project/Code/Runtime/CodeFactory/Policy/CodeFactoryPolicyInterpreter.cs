using System;
using System.Collections;
using System.Collections.Generic;

namespace ObliteratusAI.CodeFactory
{
    public readonly struct CodeFactoryCollapseDecision
    {
        public bool Collapsed { get; }
        public string Reason { get; }

        public CodeFactoryCollapseDecision(bool collapsed, string reason)
        {
            Collapsed = collapsed;
            Reason = reason;
        }
    }

    public readonly struct CodeFactoryRenderDecision
    {
        public string Source { get; }
        public string Key { get; }
        public CodeFactoryVisualRule Visual { get; }
        public bool IsFallback { get; }
        public bool IsValid => Visual != null;

        public CodeFactoryRenderDecision(string source, string key, CodeFactoryVisualRule visual, bool isFallback = false)
        {
            Source = source;
            Key = key;
            Visual = visual;
            IsFallback = isFallback;
        }
    }

    public readonly struct CodeFactoryTraversalDecision
    {
        public string Outcome { get; }
        public IReadOnlyList<string> CandidateIds { get; }
        public bool IsValid => !string.IsNullOrEmpty(Outcome);

        public CodeFactoryTraversalDecision(string outcome, IReadOnlyList<string> candidateIds)
        {
            Outcome = outcome;
            CandidateIds = candidateIds;
        }
    }

    public sealed class CodeFactoryPolicyInterpreter
    {
        private readonly CodeFactoryBundle bundle;
        private readonly Dictionary<string, CodeFactoryCollapseDecision> collapseCache =
            new Dictionary<string, CodeFactoryCollapseDecision>(StringComparer.Ordinal);

        public CodeFactoryPolicyInterpreter(CodeFactoryBundle bundle)
        {
            this.bundle = bundle ?? throw new ArgumentNullException(nameof(bundle));
        }

        public CodeFactoryCollapseDecision Collapse(CodeFactoryEntityData entity)
        {
            if (entity == null)
            {
                throw new ArgumentNullException(nameof(entity));
            }
            if (collapseCache.TryGetValue(entity.Id, out CodeFactoryCollapseDecision cached))
            {
                return cached;
            }

            CodeFactoryCollapsePolicy policy = bundle.Policy.Collapse;
            if (entity.Summary == null)
            {
                return Cache(entity.Id, false, "no summary");
            }
            foreach (Dictionary<string, string> rule in policy.NeverCollapse)
            {
                if (MatchesEntity(rule, entity))
                {
                    return Cache(entity.Id, false, "neverCollapse");
                }
            }
            if (entity.Summary.DirectChildCount == 0)
            {
                bool collapseZero = !string.Equals(policy.OnZeroChildren, "doNotCollapse", StringComparison.Ordinal);
                return Cache(entity.Id, collapseZero, "zero children");
            }

            if (string.Equals(policy.OnTiedRoles, "doNotCollapse", StringComparison.Ordinal) && HasDominantRoleTie(entity.Summary))
            {
                return Cache(entity.Id, false, "tied roles");
            }

            Dictionary<string, float> facts = new Dictionary<string, float>(StringComparer.Ordinal)
            {
                ["directChildCount"] = entity.Summary.DirectChildCount,
                ["classifiedChildCount"] = entity.Summary.ClassifiedChildCount,
                ["emittedChildCount"] = entity.Summary.EmittedChildCount,
                ["confidence"] = entity.Summary.Confidence
            };
            foreach (KeyValuePair<string, string> formula in policy.Formulas)
            {
                facts[formula.Key] = EvaluateFormula(formula.Value, entity.Summary);
            }
            foreach (KeyValuePair<string, float> requirement in policy.Requires)
            {
                if (!facts.TryGetValue(requirement.Key, out float value))
                {
                    return Cache(entity.Id, false, "missing fact " + requirement.Key);
                }
                if (value < requirement.Value)
                {
                    return Cache(entity.Id, false, requirement.Key + " under threshold");
                }
            }
            return Cache(entity.Id, true, "ok");
        }

        public CodeFactoryRenderDecision Resolve(CodeFactoryEntityData entity)
        {
            foreach (string source in bundle.Policy.Render.ResolutionOrder)
            {
                switch (source)
                {
                    case "unitTreatment":
                    {
                        string key = UnitTreatment(entity);
                        if (key != null && TryThemeKind(key, out CodeFactoryVisualRule visual))
                        {
                            return new CodeFactoryRenderDecision(source, key, visual);
                        }
                        break;
                    }
                    case "primaryRole":
                    {
                        string key = entity.PrimaryRole;
                        if (key == null)
                        {
                            break;
                        }
                        if (TryThemeRole(key, out CodeFactoryVisualRule visual))
                        {
                            return new CodeFactoryRenderDecision(source, key, visual);
                        }
                        return RoleFallback();
                    }
                    case "collapsedDominantRole":
                    {
                        string key = DominantRole(entity);
                        if (key == null)
                        {
                            break;
                        }
                        if (TryThemeRole(key, out CodeFactoryVisualRule visual))
                        {
                            return new CodeFactoryRenderDecision(source, key, visual);
                        }
                        return RoleFallback();
                    }
                    case "entityKind":
                    {
                        if (string.IsNullOrEmpty(entity.Kind))
                        {
                            break;
                        }
                        if (TryThemeKind(entity.Kind, out CodeFactoryVisualRule visual))
                        {
                            return new CodeFactoryRenderDecision(source, entity.Kind, visual);
                        }
                        return KindFallback();
                    }
                    case "themeFallback":
                        return entity.Roles != null && entity.Roles.Count > 0 ? RoleFallback() : KindFallback();
                    default:
                        return default;
                }
            }
            return default;
        }

        public CodeFactoryTraversalDecision Traverse(CodeFactoryEdgeData edge)
        {
            if (!Matches(bundle.Policy.Traversal.EligibleEdges, EdgeFacts(edge)))
            {
                return new CodeFactoryTraversalDecision("notEligible", Array.Empty<string>());
            }

            List<string> candidates = TraversableCandidates(edge);
            if (candidates == null)
            {
                return default;
            }

            Dictionary<string, object> facts = EdgeFacts(edge);
            facts["traversableCandidateCount"] = candidates.Count;
            foreach (CodeFactoryTraversalRule rule in bundle.Policy.Traversal.Rules)
            {
                if (!string.IsNullOrEmpty(rule.Otherwise))
                {
                    return new CodeFactoryTraversalDecision(rule.Otherwise, candidates);
                }
                if (rule.When != null && Matches(rule.When, facts))
                {
                    return new CodeFactoryTraversalDecision(rule.Result, candidates);
                }
            }
            return default;
        }

        public bool IsTraversable(string targetId)
        {
            if (!bundle.Entities.TryGetValue(targetId, out CodeFactoryEntityData target) ||
                bundle.ExternalIds.Contains(targetId) ||
                string.IsNullOrEmpty(target.Unit) ||
                !bundle.Entities.TryGetValue(target.Unit, out CodeFactoryEntityData unit))
            {
                return false;
            }
            return !string.Equals(unit.Addressability, "none", StringComparison.Ordinal);
        }

        public string RingFor(CodeFactoryEntityData entity, CodeFactoryRenderDecision render)
        {
            if (!string.IsNullOrEmpty(render.Visual?.Ring))
            {
                return render.Visual.Ring;
            }
            if (render.Key == "external")
            {
                return "external";
            }
            return entity.Kind switch
            {
                "container" => "application",
                "file" => "domain",
                "symbol" => "domain",
                _ => "domain"
            };
        }

        private CodeFactoryCollapseDecision Cache(string id, bool collapsed, string reason)
        {
            CodeFactoryCollapseDecision decision = new CodeFactoryCollapseDecision(collapsed, reason);
            collapseCache[id] = decision;
            return decision;
        }

        private string UnitTreatment(CodeFactoryEntityData entity)
        {
            if (!bundle.UnitIds.Contains(entity.Id))
            {
                return null;
            }
            Dictionary<string, List<string>> cityWhen = bundle.Policy.Cities.BecomesCityWhen;
            if (Allowed(cityWhen, "deploymentKind", entity.DeploymentKind) &&
                Allowed(cityWhen, "executionKind", entity.ExecutionKind))
            {
                return "city";
            }
            return "supplier";
        }

        private string DominantRole(CodeFactoryEntityData entity)
        {
            if (!Collapse(entity).Collapsed || entity.Summary?.PrimaryRoleCounts == null)
            {
                return null;
            }
            string best = null;
            int bestCount = int.MinValue;
            foreach (KeyValuePair<string, int> pair in entity.Summary.PrimaryRoleCounts)
            {
                if (pair.Value > bestCount || pair.Value == bestCount && string.CompareOrdinal(pair.Key, best) < 0)
                {
                    best = pair.Key;
                    bestCount = pair.Value;
                }
            }
            return best;
        }

        private CodeFactoryRenderDecision RoleFallback()
        {
            CodeFactoryVisualRule visual = bundle.Theme.Fallbacks?.UnknownRole;
            return new CodeFactoryRenderDecision("fallback.unknownRole", "unknownRole", visual, true);
        }

        private CodeFactoryRenderDecision KindFallback()
        {
            CodeFactoryVisualRule visual = bundle.Theme.Fallbacks?.UnknownKind;
            return new CodeFactoryRenderDecision("fallback.unknownKind", "unknownKind", visual, true);
        }

        private bool TryThemeRole(string key, out CodeFactoryVisualRule visual)
        {
            return bundle.Theme.Roles.TryGetValue(key, out visual);
        }

        private bool TryThemeKind(string key, out CodeFactoryVisualRule visual)
        {
            return bundle.Theme.Kinds.TryGetValue(key, out visual);
        }

        private List<string> TraversableCandidates(CodeFactoryEdgeData edge)
        {
            if (edge.Resolution?.Status == "ambiguous")
            {
                if (edge.Resolution.CandidateTargets == null)
                {
                    return null;
                }
                List<string> candidates = new List<string>();
                foreach (CodeFactoryCandidateData candidate in edge.Resolution.CandidateTargets)
                {
                    if (IsTraversable(candidate.Target))
                    {
                        candidates.Add(candidate.Target);
                    }
                }
                return candidates;
            }
            return IsTraversable(edge.To) ? new List<string> { edge.To } : new List<string>();
        }

        private static Dictionary<string, object> EdgeFacts(CodeFactoryEdgeData edge)
        {
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["type"] = edge.Type,
                ["truth"] = edge.Truth,
                ["crossUnit"] = edge.CrossUnit,
                ["resolution"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["status"] = edge.Resolution?.Status,
                    ["destinationOwned"] = edge.Resolution?.DestinationOwned,
                    ["pathRewritesChecked"] = edge.Resolution?.PathRewritesChecked
                }
            };
        }

        private static bool Matches(Dictionary<string, object> expected, Dictionary<string, object> facts)
        {
            foreach (KeyValuePair<string, object> pair in expected)
            {
                object actual = Dotted(facts, pair.Key);
                if (!ValueMatches(actual, pair.Value))
                {
                    return false;
                }
            }
            return true;
        }

        private static object Dotted(Dictionary<string, object> facts, string path)
        {
            object current = facts;
            foreach (string part in path.Split('.'))
            {
                if (current is not Dictionary<string, object> dictionary || !dictionary.TryGetValue(part, out current))
                {
                    return null;
                }
            }
            return current;
        }

        private static bool ValueMatches(object actual, object expected)
        {
            if (expected is IList list)
            {
                foreach (object candidate in list)
                {
                    if (ScalarEquals(actual, candidate))
                    {
                        return true;
                    }
                }
                return false;
            }
            return ScalarEquals(actual, expected);
        }

        private static bool ScalarEquals(object left, object right)
        {
            if (left == null || right == null)
            {
                return left == right;
            }
            if (left is bool leftBool && bool.TryParse(right.ToString(), out bool rightBool))
            {
                return leftBool == rightBool;
            }
            if (double.TryParse(left.ToString(), out double leftNumber) && double.TryParse(right.ToString(), out double rightNumber))
            {
                return Math.Abs(leftNumber - rightNumber) < 0.000001;
            }
            return string.Equals(left.ToString(), right.ToString(), StringComparison.Ordinal);
        }

        private static bool MatchesEntity(Dictionary<string, string> expected, CodeFactoryEntityData entity)
        {
            foreach (KeyValuePair<string, string> pair in expected)
            {
                string actual = pair.Key switch
                {
                    "boundary" => entity.Boundary,
                    "kind" => entity.Kind,
                    _ => null
                };
                if (!string.Equals(actual, pair.Value, StringComparison.Ordinal))
                {
                    return false;
                }
            }
            return true;
        }

        private static bool HasDominantRoleTie(CodeFactorySummaryData summary)
        {
            int max = int.MinValue;
            int maxCount = 0;
            foreach (int value in summary.PrimaryRoleCounts.Values)
            {
                if (value > max)
                {
                    max = value;
                    maxCount = 1;
                }
                else if (value == max)
                {
                    maxCount++;
                }
            }
            return maxCount > 1;
        }

        private static float EvaluateFormula(string expression, CodeFactorySummaryData summary)
        {
            return expression switch
            {
                "classifiedChildCount / directChildCount" =>
                    Divide(summary.ClassifiedChildCount, summary.DirectChildCount),
                "max(primaryRoleCounts) / classifiedChildCount" =>
                    Divide(Max(summary.PrimaryRoleCounts), summary.ClassifiedChildCount),
                _ => throw new InvalidOperationException("Unsupported CodeFactory formula: " + expression)
            };
        }

        private static float Divide(float numerator, float denominator)
        {
            return denominator == 0f ? 0f : numerator / denominator;
        }

        private static int Max(Dictionary<string, int> values)
        {
            int max = 0;
            foreach (int value in values.Values)
            {
                max = Math.Max(max, value);
            }
            return max;
        }

        private static bool Allowed(Dictionary<string, List<string>> rule, string key, string value)
        {
            return rule.TryGetValue(key, out List<string> values) && values.Contains(value);
        }
    }
}
