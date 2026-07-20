#!/usr/bin/env python3
"""
Contract check for the codefactory file set.

Run:  uv run --with pyyaml check.py
      python3 check.py          (if pyyaml is already installed)

The previous version reimplemented the policy in Python and then tested
that reimplementation. Emptying traversal.rules left it reporting PASS,
which meant the tests were green while the thing they tested had been
deleted.

Everything below now INTERPRETS the policy files. If a rule is not in
policy, the behaviour does not happen. The mutation suite at the bottom
proves it by breaking each contract on purpose and requiring a catch.
"""
from pathlib import Path
import copy
import sys

try:
    import yaml
except ModuleNotFoundError:
    sys.exit("pyyaml not found. run:  uv run --with pyyaml check.py")

HERE = Path(__file__).parent
load = lambda n: yaml.safe_load((HERE / n).read_text())

MISSING = object()


# =============================================================
# POLICY INTERPRETER
# Nothing here hardcodes an outcome. Every decision walks the
# structures in example-policy.yml.
# =============================================================

def dotted(facts, path):
    cur = facts
    for key in path.split("."):
        if not isinstance(cur, dict) or key not in cur:
            return MISSING
        cur = cur[key]
    return cur


def matches(when, facts):
    for path, want in when.items():
        got = dotted(facts, path)
        if isinstance(want, list):
            if got not in want:
                return False
        elif got != want:
            return False
    return True


def formula(expr, namespace):
    """Evaluate a policy formula. policy.yml is the trusted contract, so
    evaluating its arithmetic is fine. theme.yml is untrusted and nothing
    here ever evaluates anything from it."""
    env = {"max": lambda d: max(d.values()) if isinstance(d, dict) else max(d)}
    try:
        return eval(expr, {"__builtins__": {}, **env}, dict(namespace))
    except ZeroDivisionError:
        return 0.0


class World:
    def __init__(self, project, policy, theme, identity):
        self.P, self.POL, self.T, self.ID = project, policy, theme, identity
        self.units = {u["id"]: u for u in project["units"]}
        self.nodes = {n["id"]: n for n in project["nodes"]}
        self.res = {r["id"]: r for r in project.get("resources") or []}
        self.ext = {e["id"]: e for e in project.get("externals") or []}
        self.edges = project["edges"]
        self.all = {**self.units, **self.nodes, **self.res, **self.ext}
        self.collapsed = {i: self.collapse(e)[0] for i, e in self.all.items()}

    # ---------- collapsing ----------

    def collapse(self, node):
        c = self.POL["collapse"]
        summary = node.get("summary")
        if not summary:
            return False, "no summary"
        for rule in c.get("neverCollapse") or []:
            if all(node.get(k) == v for k, v in rule.items()):
                return False, "neverCollapse"
        if not summary.get("directChildCount"):
            return c.get("onZeroChildren") != "doNotCollapse", "zero children"
        computed = {name: formula(expr, summary)
                    for name, expr in c["formulas"].items()}
        facts = {**summary, **computed}
        for key, floor in c["requires"].items():
            # A requires key with no matching fact is policy drift, not
            # a pass. Fail loudly rather than skipping the test.
            if facts.get(key, MISSING) is MISSING:
                return False, f"requires.{key} has no fact"
            if facts[key] < floor:
                return False, f"{key}={facts[key]:.2f} under {floor}"
        return True, "ok"

    # ---------- appearance ----------

    def unit_treatment(self, ent):
        if ent["id"] not in self.units:
            return None
        w = self.POL["cities"]["becomesCityWhen"]
        if (ent.get("deploymentKind") in w["deploymentKind"]
                and ent.get("executionKind") in w["executionKind"]):
            return "city"
        return "supplier"

    def primary_role(self, ent):
        roles = ent.get("roles")
        return roles[0]["role"] if roles else None

    def collapsed_dominant(self, ent):
        if not self.collapsed.get(ent["id"]):
            return None
        counts = (ent.get("summary") or {}).get("primaryRoleCounts") or {}
        return max(counts, key=counts.get) if counts else None

    def entity_kind(self, ent):
        return ent.get("kind")

    def resolve(self, ent):
        """Walk policy.render.resolutionOrder. Returns (source, themeKey),
        or (None, None) when the order never produces a mapped result."""
        table = {
            "unitTreatment": (self.unit_treatment, "kinds"),
            "primaryRole": (self.primary_role, "roles"),
            "collapsedDominantRole": (self.collapsed_dominant, "roles"),
            "entityKind": (self.entity_kind, "kinds"),
        }
        fallbacks = self.T.get("fallbacks") or {}
        for source in self.POL["render"]["resolutionOrder"]:
            if source == "themeFallback":
                fb = "unknownRole" if ent.get("roles") else "unknownKind"
                return (f"fallback.{fb}", fb) if fb in fallbacks else (None, None)
            if source not in table:
                return None, None            # unknown source name is drift
            fn, section = table[source]
            value = fn(ent)
            if value is None:
                continue
            if value in (self.T.get(section) or {}):
                return source, value
            fb = "unknownRole" if section == "roles" else "unknownKind"
            return (f"fallback.{fb}", fb) if fb in fallbacks else (None, None)
        return None, None

    # ---------- traversal ----------

    def traversable(self, target_id):
        target = self.all.get(target_id)
        if target is None or target_id in self.ext:
            return False
        unit = self.units.get(target.get("unit"))
        return bool(unit) and unit.get("addressability") != "none"

    def candidates(self, edge):
        res = edge.get("resolution") or {}
        if res.get("status") == "ambiguous":
            listed = res.get("candidateTargets")
            if listed is None:
                return None                  # ambiguous with no list is invalid
            return [c["target"] for c in listed if self.traversable(c["target"])]
        return [edge["to"]] if self.traversable(edge["to"]) else []

    def traverse(self, edge):
        t = self.POL["traversal"]
        if not matches(t["eligibleEdges"], edge):
            return "notEligible", []
        cands = self.candidates(edge)
        if cands is None:
            return None, []
        facts = {
            "type": edge["type"],
            "truth": edge.get("truth"),
            "crossUnit": edge.get("crossUnit", False),
            "resolution": edge.get("resolution") or {},
            "traversableCandidateCount": len(cands),
        }
        for rule in t["rules"]:
            if "otherwise" in rule:
                return rule["otherwise"], cands
            if matches(rule["when"], facts):
                return rule["result"], cands
        return None, cands                   # no rule matched at all


# =============================================================
# FIXTURE EXPECTATIONS
# Printing an outcome is not testing it. These pin the answers.
# =============================================================

EXPECTED_COLLAPSE = {
    "n:6e02c9": True,     # routes,  uniform
    "n:af8302": True,     # models,  uniform
    "n:c410d8": False,    # billing, mixed
    "n:e7f221": True,     # shared,  uniform
}

EXPECTED_TRAVERSAL = {
    "e:44c802": "confirmFirst",      # literal match, rewrites unchecked
    "e:44c803": "showCandidates",    # three candidates
    "e:9a7710": "notTraversable",    # leaves the world
}

EXPECTED_RESOLUTION = {
    "n:u2b8e1": "unitTreatment",
    "n:32ff9c": "primaryRole",
    "n:6e02c9": "collapsedDominantRole",
    "n:c410d8": "entityKind",
    "n:x0091c": "entityKind",
}


# =============================================================
# SUITE
# =============================================================

def run(P, POL, T, ID, verbose=True):
    fails = []

    def check(ok, msg):
        if verbose:
            print(("  ok    " if ok else "  FAIL  ") + msg)
        if not ok:
            fails.append(msg)

    def section(name):
        if verbose:
            print("\n" + name)

    W = World(P, POL, T, ID)

    section("versions and compatibility")
    check(P.get("schema") == "codefactory/project", "project schema id")
    check(POL.get("schema") == "codefactory/policy", "policy schema id")
    check(T.get("schema") == "codefactory/theme", "theme schema id")
    check(ID.get("schema") == "codefactory/identity", "identity schema id")
    check(all(d.get("schemaVersion") == 0 for d in (P, POL, T, ID)),
          "every schemaVersion supported")
    pm = str(P.get("ontologyVersion", "")).split(".")[0]
    tm = str(T.get("ontologyVersion", "")).split(".")[0]
    check(bool(pm) and pm == tm,
          f"ontology majors agree (project {pm}, theme {tm})")

    section("references")
    ids = (list(W.units) + list(W.nodes) + list(W.res) + list(W.ext)
           + [e["id"] for e in W.edges])
    check(len(ids) == len(set(ids)), "no duplicate ids")
    dangling = []
    for e in W.edges:
        for k in ("from", "to"):
            if e[k] not in W.all:
                dangling.append(e[k])
        for c in (e.get("resolution") or {}).get("candidateTargets") or []:
            if c["target"] not in W.all:
                dangling.append(c["target"])
    for n in W.nodes.values():
        for k in ("displayParent", "unit"):
            if n.get(k) and n[k] not in W.all:
                dangling.append(n[k])
    check(not dangling, f"no dangling references {dangling or ''}")

    section("summary invariants")
    bad = []
    for n in W.nodes.values():
        s = n.get("summary")
        if not s:
            continue
        d, c, em = (s["directChildCount"], s["classifiedChildCount"],
                    s["emittedChildCount"])
        counts = s.get("primaryRoleCounts") or {}
        if not 0 <= c <= d:
            bad.append(f"{n['name']} classified {c} of {d}")
        if not 0 <= em <= d:
            bad.append(f"{n['name']} emitted {em} of {d}")
        if sum(counts.values()) != c:
            bad.append(f"{n['name']} counts sum {sum(counts.values())} != {c}")
        if not 0 <= s.get("confidence", 0) <= 1:
            bad.append(f"{n['name']} confidence out of range")
    check(not bad, f"summary counts internally consistent {bad or ''}")

    section("identity registry")
    check(ID.get("workspaceId") == P.get("workspaceId"),
          "workspace ids match between project and registry")
    exempt = set((ID.get("exempt") or {}).get("kinds") or [])
    needs = {i: e for i, e in W.all.items() if e.get("kind") not in exempt}
    unregistered = sorted(set(needs) - set(ID["entities"]))
    check(not unregistered, f"every stable entity registered {unregistered or ''}")
    live = set(ID["entities"])
    stones = {t["id"] for t in (ID.get("tombstones") or {}).get("entries") or []}
    check(not (live & stones), f"no id both live and tombstoned {sorted(live & stones) or ''}")
    mismatch = [i for i, e in ID["entities"].items()
                if i in W.all and W.all[i].get("path")
                and W.all[i]["path"] != e.get("currentPath")]
    check(not mismatch, f"registry paths agree with project {mismatch or ''}")

    section("render resolution")
    unresolved = [i for i, e in W.all.items() if W.resolve(e)[0] is None]
    check(not unresolved, f"every entity resolves {unresolved or ''}")
    wrong = {i: W.resolve(W.all[i])[0] for i, want in EXPECTED_RESOLUTION.items()
             if i in W.all and W.resolve(W.all[i])[0] != want}
    check(not wrong, f"resolutions match expectations {wrong or ''}")
    fell = [i for i, e in W.all.items() if str(W.resolve(e)[0]).startswith("fallback")]
    check(not fell, f"nothing in the fixture needs a fallback {fell or ''}")

    section("collapse")
    got = {}
    for i in EXPECTED_COLLAPSE:
        ok, why = W.collapse(W.all[i])
        got[i] = ok
        if verbose:
            print(f"  {W.all[i]['name']:<9} {'collapse' if ok else 'expand':<9} {why}")
    check(got == EXPECTED_COLLAPSE, f"collapse matches expectations {got}")

    section("traversal")
    outcomes = {}
    for e in W.edges:
        outcome, cands = W.traverse(e)
        outcomes[e["id"]] = outcome
        if verbose and outcome != "notEligible":
            print(f"  {e['id']}  {str(outcome):<15} candidates={len(cands)}")
    check(None not in outcomes.values(),
          f"every edge matched a rule {[i for i, o in outcomes.items() if o is None]}")
    wrong = {i: outcomes.get(i) for i, want in EXPECTED_TRAVERSAL.items()
             if outcomes.get(i) != want}
    check(not wrong, f"traversal matches expectations {wrong or ''}")
    unsafe = [e["id"] for e in W.edges
              if outcomes.get(e["id"]) == "autoTraverse"
              and not (e.get("resolution") or {}).get("pathRewritesChecked")]
    check(not unsafe, f"nothing auto traverses unverified {unsafe or ''}")
    amb = [e["id"] for e in W.edges
           if (e.get("resolution") or {}).get("status") == "ambiguous"
           and not e["resolution"].get("candidateTargets")]
    check(not amb, f"every ambiguous edge lists candidates {amb or ''}")

    section("edge semantics")
    counted = POL["edgeSemantics"]["structuralMetricsCountStatus"]
    check("ambiguous" not in counted,
          "ambiguous edges excluded from structural metrics")

    section("separation of the three contracts")

    def keys_of(obj):
        out = set()
        if isinstance(obj, dict):
            for k, v in obj.items():
                out.add(k)
                out |= keys_of(v)
        elif isinstance(obj, list):
            for v in obj:
                out |= keys_of(v)
        return out

    def strings_of(obj):
        if isinstance(obj, dict):
            return [s for v in obj.values() for s in strings_of(v)]
        if isinstance(obj, list):
            return [s for v in obj for s in strings_of(v)]
        return [obj] if isinstance(obj, str) else []

    APPEARANCE = {"colour", "color", "form", "label", "ring", "opacity",
                  "stroke", "saturation", "placement"}
    POLICY_KEYS = {"travel", "requires", "rules", "resolutionOrder",
                   "overridesWinOver", "confidenceFloor", "writeAnswerTo"}
    check(not (keys_of(P) & APPEARANCE),
          f"project carries no appearance {sorted(keys_of(P) & APPEARANCE)}")
    check(not (keys_of(T) & POLICY_KEYS),
          f"theme carries no policy {sorted(keys_of(T) & POLICY_KEYS)}")
    paths = [s for s in strings_of(T) if "/" in s and not s.startswith("codefactory/")]
    check(not paths, f"theme carries no path {paths}")

    section("synthetic unknowns reach their fallbacks")
    fb = T.get("fallbacks") or {}
    probes = [("unknownRole", {"id": "n:s1", "kind": "file",
                               "roles": [{"role": "quantumThing"}]}),
              ("unknownKind", {"id": "n:s2", "kind": "hologram"})]
    for want, ent in probes:
        source, _ = W.resolve(ent)
        check(source == f"fallback.{want}", f"{want} fires (got {source})")
    check("unknownEdge" in fb, "unknownEdge fallback declared")
    check("unknownTruth" in fb, "unknownTruth fallback declared")

    return fails


# =============================================================
# MUTATION SUITE
# Break each contract on purpose. A checker that still passes is
# not checking anything.
# =============================================================

MUTATIONS = {
    "traversal.rules emptied":
        lambda P, POL, T, ID: POL["traversal"].update(rules=[]),
    "resolutionOrder reduced to themeFallback":
        lambda P, POL, T, ID: POL["render"].update(resolutionOrder=["themeFallback"]),
    "theme fallbacks.unknownKind removed":
        lambda P, POL, T, ID: T["fallbacks"].pop("unknownKind"),
    "candidateTargets removed":
        lambda P, POL, T, ID: [e["resolution"].pop("candidateTargets")
                               for e in P["edges"]
                               if (e.get("resolution") or {}).get("candidateTargets")],
    "collapse threshold raised so nothing collapses":
        lambda P, POL, T, ID: POL["collapse"]["requires"].update(uniformity=1.5),
    "pathRewritesChecked forced true":
        lambda P, POL, T, ID: [e["resolution"].update(pathRewritesChecked=True)
                               for e in P["edges"] if e.get("resolution")],
    "identity workspaceId changed":
        lambda P, POL, T, ID: ID.update(workspaceId="w:wrong"),
    "an identity entry removed":
        lambda P, POL, T, ID: ID["entities"].pop("n:1b5e40"),
    "a theme role mapping removed":
        lambda P, POL, T, ID: T["roles"].pop("persistence"),
    "summary counts made inconsistent":
        lambda P, POL, T, ID: next(n for n in P["nodes"]
                                   if n.get("summary"))["summary"].update(
                                       classifiedChildCount=99),
}


def main():
    names = ("example-project.yml", "example-policy.yml",
             "example-theme.yml", "example-identity.yml")
    files = [load(n) for n in names]

    print("=" * 62)
    print("CONTRACT CHECK")
    print("=" * 62)
    fails = run(*files)

    print("\n" + "=" * 62)
    print("MUTATION CHECK   (every line must be caught)")
    print("=" * 62)
    missed = []
    for name, mutate in MUTATIONS.items():
        P, POL, T, ID = copy.deepcopy(files)
        try:
            mutate(P, POL, T, ID)
            caught = bool(run(P, POL, T, ID, verbose=False))
        except Exception:
            caught = True          # a crash is a catch, just an ugly one
        print(f"  {'caught  ' if caught else 'MISSED  '}{name}")
        if not caught:
            missed.append(name)

    print()
    if fails or missed:
        print(f"{len(fails)} contract failures, {len(missed)} mutations missed")
        return 1
    print("PASS")
    return 0


if __name__ == "__main__":
    sys.exit(main())
