// Programme d'essai : répond comme le fera « victory.exe hardware », avec l'exemple de
// réponse donné pour le launcher (plus un champ inconnu, pour vérifier que le launcher
// ne s'arrête pas sur ce qu'il ne connaît pas). Sert seulement aux essais.
using System;
using System.Text;

static class Materiel
{
    static int Main(string[] args)
    {
        if (args.Length < 1 || args[0] != "hardware")
        {
            Console.Error.WriteLine("error: unrecognized subcommand");
            return 2;
        }
        Console.OutputEncoding = new UTF8Encoding(false);
        Console.Out.Write(
            "{\"version\":1,\"build\":\"HNH-2026.12.04.8\","
            + "\"cpu\":{\"name\":\"Intel(R) Core(TM) i9-14900KF\",\"logical\":32,\"physical\":24,\"avx2\":true},"
            + "\"ram_mb\":32768,"
            + "\"champ_inconnu\":{\"a\":[1,2,3],\"b\":null},"
            + "\"adapters\":[{\"name\":\"NVIDIA GeForce RTX 5080\",\"vendor\":\"nvidia\",\"dedicated_mb\":16303,\"chosen\":true,\"driver\":\"32.0.15.9144\","
            + "\"d3d12\":{\"ok\":true,\"feature_level\":\"12_2\",\"shader_model\":\"6.8\",\"mesh_shaders\":true,\"sampler_feedback\":true,\"vrs_tier\":2,\"raytracing\":true,\"ultimate\":true,\"gpu_upload_heaps\":true}}],"
            + "\"needs\":[{\"what\":\"mesh_shaders\",\"met\":true,\"blocking\":true,\"text_fr\":\"Les mesh shaders sont pr\\u00e9sents : le jeu peut dessiner sa g\\u00e9om\\u00e9trie.\"}],"
            + "\"preset\":\"series-x\",\"preset_why_fr\":\"16 Go de m\\u00e9moire vid\\u00e9o et 32 Go de m\\u00e9moire vive : qualit\\u00e9 maximale.\"}\n");
        return 0;
    }
}
