using System;
using Trivial.Mono.Cecil;
using Trivial.Mono.Cecil.Cil;

internal static class Program
{
    private static int Main(string[] args)
    {
        if (args.Length < 2 || args.Length > 3)
        {
            Console.Error.WriteLine("usage: InspectIL <assembly> <full-type-name> [method-name]");
            Console.Error.WriteLine("   or: InspectIL <assembly> --find-string <text>");
            return 2;
        }

        using (ModuleDefinition module = ModuleDefinition.ReadModule(args[0]))
        {
            if (args.Length == 3 && args[1] == "--find-string")
            {
                foreach (TypeDefinition candidate in module.Types)
                {
                    FindString(candidate, args[2]);
                }
                return 0;
            }

            TypeDefinition type = module.GetType(args[1]);
            if (type == null)
            {
                Console.Error.WriteLine("type not found");
                return 3;
            }

            if (args.Length == 2)
            {
                foreach (FieldDefinition field in type.Fields)
                {
                    Console.WriteLine(field.FullName);
                }
                foreach (PropertyDefinition property in type.Properties)
                {
                    Console.WriteLine(property.FullName);
                }
                foreach (MethodDefinition method in type.Methods)
                {
                    Console.WriteLine(method.FullName);
                }
                return 0;
            }

            foreach (MethodDefinition method in type.Methods)
            {
                if (method.Name != args[2] || !method.HasBody)
                {
                    continue;
                }
                Console.WriteLine(method.FullName);
                foreach (ParameterDefinition parameter in method.Parameters)
                {
                    Console.WriteLine(
                        "parameter "
                        + parameter.Index
                        + ": "
                        + parameter.Name
                        + " ("
                        + parameter.ParameterType.FullName
                        + ")");
                }
                foreach (Instruction instruction in method.Body.Instructions)
                {
                    Console.WriteLine(instruction);
                }
            }
        }
        return 0;
    }

    private static void FindString(TypeDefinition type, string text)
    {
        foreach (MethodDefinition method in type.Methods)
        {
            if (!method.HasBody)
            {
                continue;
            }
            foreach (Instruction instruction in method.Body.Instructions)
            {
                if (instruction.Operand is string value
                    && value.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    Console.WriteLine(method.FullName + " | " + instruction);
                }
            }
        }
        foreach (TypeDefinition nested in type.NestedTypes)
        {
            FindString(nested, text);
        }
    }
}
