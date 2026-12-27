namespace Caixinha.SceneWriter {
    /// <summary>Imports the four caixinha versions in scene mode, then writes the Caixinha scene, its build configuration and its boot-scene routing into an existing project.</summary>
    public static class Program {
        /// <summary>Runs the import and the generator for the project root passed as the only argument.</summary>
        /// <param name="args">Absolute path of the Caixinha project root.</param>
        /// <returns>Zero on success; one when generation fails.</returns>
        public static async Task<int> Main(string[] args) {
            try {
                if (args.Length != 1) {
                    throw new ArgumentException("Usage: Caixinha.SceneWriter <project-root>");
                }
                string projectRoot = Path.GetFullPath(args[0]);
                new CaixinhaModelImporter(projectRoot).ImportAll();
                new CaixinhaFloorMaterialWriter().Write(projectRoot);
                await new CaixinhaSceneGenerator().GenerateAsync(projectRoot);
                return 0;
            } catch (Exception exception) {
                Console.Error.WriteLine(exception);
                return 1;
            }
        }
    }
}
