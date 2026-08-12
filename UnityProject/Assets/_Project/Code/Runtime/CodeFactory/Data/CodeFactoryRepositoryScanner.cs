using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace ObliteratusAI.CodeFactory
{
    /// <summary>
    /// Builds a sparse, read-only CodeFactory contract from the repository
    /// linked at the city terminal. The scanner deliberately ignores build
    /// output, packages, secrets and binary assets; it never writes into the
    /// linked repository.
    /// </summary>
    public static class CodeFactoryRepositoryScanner
    {
        private const int MaxFilesSeen = 10000;
        private const int MaxDepth = 14;
        private const int MaxModules = 12;
        private const int MaxFilesPerModule = 5;

        private static readonly HashSet<string> IgnoredDirectories = new HashSet<string>(
            new[]
            {
                ".git", ".svn", ".hg", ".idea", ".vs", ".vscode", ".next", ".nuxt",
                "Library", "Temp", "Logs", "obj", "bin", "Build", "Builds", "dist",
                "coverage", "node_modules", "Packages", "UserSettings", "DerivedData"
            },
            StringComparer.OrdinalIgnoreCase);

        private static readonly HashSet<string> WrapperDirectories = new HashSet<string>(
            new[]
            {
                "src", "source", "app", "apps", "lib", "libs", "packages", "assets",
                "_project", "code", "scripts", "runtime", "editor"
            },
            StringComparer.OrdinalIgnoreCase);

        private static readonly HashSet<string> SourceExtensions = new HashSet<string>(
            new[]
            {
                ".cs", ".asmdef", ".shader", ".compute", ".js", ".jsx", ".ts", ".tsx",
                ".py", ".rb", ".go", ".rs", ".java", ".kt", ".swift", ".cpp", ".cc",
                ".c", ".h", ".hpp", ".php", ".sql", ".graphql", ".proto", ".css",
                ".scss", ".html", ".vue", ".svelte", ".json", ".yml", ".yaml", ".toml",
                ".xml", ".md", ".uxml", ".uss"
            },
            StringComparer.OrdinalIgnoreCase);

        public sealed class ScanResult
        {
            public CodeFactoryBundle Bundle { get; internal set; }
            public string ActiveUnitId { get; internal set; }
            public string RootPath { get; internal set; }
            public int FilesSeen { get; internal set; }
            public int FilesEmitted { get; internal set; }
        }

        private sealed class Candidate
        {
            public string Relative;
            public string Module;
            public string ModulePath;
            public string Role;
            public int Score;
        }

        public static ScanResult Scan(string rootPath, string visualContractDirectory)
        {
            if (string.IsNullOrWhiteSpace(rootPath) || !Directory.Exists(rootPath))
            {
                throw new DirectoryNotFoundException("The linked repository folder is unavailable: " + rootPath);
            }

            string root = Path.GetFullPath(rootPath).TrimEnd(Path.DirectorySeparatorChar);
            List<Candidate> candidates = Discover(root, out int filesSeen);
            if (candidates.Count == 0)
            {
                throw new InvalidDataException("No source or contract files were found in the linked folder.");
            }

            List<IGrouping<string, Candidate>> moduleGroups = candidates
                .GroupBy(candidate => candidate.Module, StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(group => group.Count())
                .ThenBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
                .Take(MaxModules)
                .ToList();

            string workspaceId = "w:" + StableToken(root, 8);
            string unitId = "n:u" + StableToken(root + "|unit", 8);
            string rootId = "n:" + StableToken(root + "|root", 10);
            CodeFactoryProjectData project = new CodeFactoryProjectData
            {
                Schema = "codefactory/project",
                SchemaVersion = 0,
                OntologyVersion = "1.0",
                GraphCompleteness = "sparse",
                WorkspaceId = workspaceId
            };
            CodeFactoryIdentityData identity = new CodeFactoryIdentityData
            {
                Schema = "codefactory/identity",
                SchemaVersion = 0,
                WorkspaceId = workspaceId,
                Exempt = new CodeFactoryIdentityExempt(),
                Tombstones = new CodeFactoryTombstones
                {
                    RetainFor = "90d",
                    Entries = new List<CodeFactoryTombstoneEntry>()
                }
            };

            string repositoryName = new DirectoryInfo(root).Name;
            project.Units.Add(new CodeFactoryEntityData
            {
                Id = unitId,
                Kind = "city",
                Name = repositoryName,
                ExecutionKind = DetectExecutionKind(root),
                DeploymentKind = "independent",
                Addressability = "local",
                Confidence = 0.85f
            });
            identity.Entities[unitId] = new CodeFactoryIdentityEntry();

            project.Nodes.Add(new CodeFactoryEntityData
            {
                Id = rootId,
                Unit = unitId,
                Kind = "container",
                Name = repositoryName,
                Path = ".",
                Confidence = 1f
            });
            identity.Entities[rootId] = new CodeFactoryIdentityEntry { CurrentPath = "." };

            int emitted = 0;
            foreach (IGrouping<string, Candidate> group in moduleGroups)
            {
                List<Candidate> all = group
                    .OrderByDescending(candidate => candidate.Score)
                    .ThenBy(candidate => candidate.Relative, StringComparer.Ordinal)
                    .ToList();
                string modulePath = all[0].ModulePath;
                string moduleId = "n:" + StableToken(root + "|module|" + group.Key, 10);
                Dictionary<string, int> roleCounts = all
                    .GroupBy(candidate => candidate.Role, StringComparer.Ordinal)
                    .ToDictionary(role => role.Key, role => role.Count(), StringComparer.Ordinal);
                project.Nodes.Add(new CodeFactoryEntityData
                {
                    Id = moduleId,
                    Unit = unitId,
                    DisplayParent = rootId,
                    Kind = "container",
                    Name = group.Key,
                    Path = modulePath,
                    Confidence = 0.9f,
                    Summary = new CodeFactorySummaryData
                    {
                        DirectChildCount = all.Count,
                        ClassifiedChildCount = all.Count,
                        EmittedChildCount = Math.Min(MaxFilesPerModule, all.Count),
                        PrimaryRoleCounts = roleCounts,
                        Confidence = 0.82f
                    }
                });
                identity.Entities[moduleId] = new CodeFactoryIdentityEntry { CurrentPath = modulePath };

                foreach (Candidate candidate in all.Take(MaxFilesPerModule))
                {
                    string fileId = "n:" + StableToken(root + "|file|" + candidate.Relative, 10);
                    project.Nodes.Add(new CodeFactoryEntityData
                    {
                        Id = fileId,
                        Unit = unitId,
                        DisplayParent = moduleId,
                        Kind = "file",
                        Name = Path.GetFileName(candidate.Relative),
                        Path = candidate.Relative,
                        Confidence = 0.8f,
                        Roles = new List<CodeFactoryRoleData>
                        {
                            new CodeFactoryRoleData { Role = candidate.Role, Confidence = 0.8f }
                        }
                    });
                    identity.Entities[fileId] = new CodeFactoryIdentityEntry
                    {
                        CurrentPath = candidate.Relative
                    };
                    emitted++;
                }
            }

            CodeFactoryPolicyData policy = CodeFactoryYamlLoader.Load<CodeFactoryPolicyData>(
                Path.Combine(visualContractDirectory, "example-policy.yml"));
            CodeFactoryThemeData theme = CodeFactoryYamlLoader.Load<CodeFactoryThemeData>(
                Path.Combine(visualContractDirectory, "example-theme.yml"));
            CodeFactoryBundle bundle = new CodeFactoryBundle(project, policy, theme, identity);
            List<string> errors = CodeFactoryValidator.Validate(bundle);
            if (errors.Count > 0)
            {
                throw new InvalidDataException(
                    "Linked repository contract validation failed:\n- " + string.Join("\n- ", errors));
            }

            return new ScanResult
            {
                Bundle = bundle,
                ActiveUnitId = unitId,
                RootPath = root,
                FilesSeen = filesSeen,
                FilesEmitted = emitted
            };
        }

        private static List<Candidate> Discover(string root, out int filesSeen)
        {
            List<Candidate> result = new List<Candidate>();
            Queue<(DirectoryInfo directory, int depth)> pending =
                new Queue<(DirectoryInfo, int)>();
            pending.Enqueue((new DirectoryInfo(root), 0));
            filesSeen = 0;

            while (pending.Count > 0 && filesSeen < MaxFilesSeen)
            {
                (DirectoryInfo directory, int depth) = pending.Dequeue();
                FileInfo[] files;
                DirectoryInfo[] children;
                try
                {
                    files = directory.GetFiles();
                    children = directory.GetDirectories();
                }
                catch (UnauthorizedAccessException)
                {
                    continue;
                }
                catch (IOException)
                {
                    continue;
                }

                foreach (FileInfo file in files)
                {
                    if (filesSeen++ >= MaxFilesSeen || !IsCandidate(file))
                    {
                        continue;
                    }
                    string relative = RelativePath(root, file.FullName);
                    ResolveModule(relative, out string module, out string modulePath);
                    string role = Classify(relative);
                    result.Add(new Candidate
                    {
                        Relative = relative,
                        Module = module,
                        ModulePath = modulePath,
                        Role = role,
                        Score = CandidateScore(relative, role)
                    });
                }

                if (depth >= MaxDepth)
                {
                    continue;
                }
                Array.Sort(children, (left, right) => string.CompareOrdinal(left.Name, right.Name));
                foreach (DirectoryInfo child in children)
                {
                    if (IgnoredDirectories.Contains(child.Name) || child.Name.StartsWith(".", StringComparison.Ordinal) ||
                        (child.Attributes & FileAttributes.ReparsePoint) != 0)
                    {
                        continue;
                    }
                    pending.Enqueue((child, depth + 1));
                }
            }
            return result;
        }

        private static bool IsCandidate(FileInfo file)
        {
            if ((file.Attributes & FileAttributes.ReparsePoint) != 0 || file.Length > 2 * 1024 * 1024)
            {
                return false;
            }
            return SourceExtensions.Contains(file.Extension) ||
                string.Equals(file.Name, "Dockerfile", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(file.Name, "Makefile", StringComparison.OrdinalIgnoreCase);
        }

        private static void ResolveModule(string relative, out string module, out string modulePath)
        {
            string[] parts = relative.Split('/');
            int directoryCount = Math.Max(0, parts.Length - 1);
            if (directoryCount == 0)
            {
                module = "Repository root";
                modulePath = ".";
                return;
            }

            int moduleIndex = 0;
            for (int i = 0; i < directoryCount - 1; i++)
            {
                if (WrapperDirectories.Contains(parts[i]))
                {
                    moduleIndex = i + 1;
                }
            }
            moduleIndex = Math.Min(moduleIndex, directoryCount - 1);
            module = parts[moduleIndex];
            modulePath = string.Join("/", parts.Take(moduleIndex + 1));
        }

        private static string Classify(string relative)
        {
            string lower = relative.ToLowerInvariant();
            string file = Path.GetFileNameWithoutExtension(lower);
            string extension = Path.GetExtension(lower);
            if (lower.Contains("test") || lower.Contains("spec")) return "test";
            if (lower.Contains("auth") || lower.Contains("security") || lower.Contains("permission")) return "security";
            if (extension == ".sql" || lower.Contains("database") || lower.Contains("model")) return "persistence";
            if (extension == ".tsx" || extension == ".jsx" || extension == ".css" || extension == ".scss" ||
                extension == ".uxml" || extension == ".uss") return "presentation";
            if (extension == ".json" || extension == ".yml" || extension == ".yaml" || extension == ".toml" ||
                extension == ".xml" || extension == ".proto" || lower.Contains("schema")) return "dataContract";
            if (lower.Contains("config") || lower.Contains("settings") || lower.Contains("projectversion")) return "config";
            if (lower.Contains("editor/") || lower.Contains("build") || file == "makefile") return "tooling";
            if (file == "main" || file == "program" || file == "server" || file == "index") return "entrypoint";
            return "logic";
        }

        private static int CandidateScore(string relative, string role)
        {
            int depth = relative.Count(character => character == '/');
            int score = Math.Max(0, 30 - depth * 2);
            if (role == "entrypoint") score += 50;
            if (role == "config" || role == "dataContract") score += 20;
            if (role == "test") score += 12;
            string name = Path.GetFileName(relative).ToLowerInvariant();
            if (name.StartsWith("readme", StringComparison.Ordinal)) score += 25;
            return score;
        }

        private static string DetectExecutionKind(string root)
        {
            if (File.Exists(Path.Combine(root, "package.json")) ||
                File.Exists(Path.Combine(root, "ProjectSettings", "ProjectVersion.txt")) ||
                Directory.GetFiles(root, "*.csproj", SearchOption.TopDirectoryOnly).Length > 0)
            {
                return "process";
            }
            return "static";
        }

        private static string RelativePath(string root, string absolute)
        {
            Uri rootUri = new Uri(root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar);
            return Uri.UnescapeDataString(rootUri.MakeRelativeUri(new Uri(absolute)).ToString())
                .Replace('\\', '/');
        }

        private static string StableToken(string value, int length)
        {
            using SHA256 sha = SHA256.Create();
            byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(value));
            StringBuilder token = new StringBuilder(bytes.Length * 2);
            foreach (byte valueByte in bytes)
            {
                token.Append(valueByte.ToString("x2"));
            }
            return token.ToString(0, Math.Min(length, token.Length));
        }
    }
}
