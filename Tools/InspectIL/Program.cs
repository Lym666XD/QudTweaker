using System;
using Trivial.Mono.Cecil;
using Trivial.Mono.Cecil.Cil;

internal static class Program
{
    private static int Main(string[] args)
    {
        if (args.Length != 3)
        {
            Console.Error.WriteLine("usage: InspectIL <assembly> <full-type-name> <method-name>");
            return 2;
        }

        using (ModuleDefinition module = ModuleDefinition.ReadModule(args[0]))
        {
            TypeDefinition type = module.GetType(args[1]);
            if (type == null)
            {
                Console.Error.WriteLine("type not found");
                return 3;
            }

            foreach (MethodDefinition method in type.Methods)
            {
                if (method.Name != args[2] || !method.HasBody)
                {
                    continue;
                }
                Console.WriteLine(method.FullName);
                foreach (Instruction instruction in method.Body.Instructions)
                {
                    Console.WriteLine(instruction);
                }
            }
        }
        return 0;
    }
}
