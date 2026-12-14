// usage: patcher <in Assembly-CSharp.dll> <DramatisPersonae.dll> <out Assembly-CSharp.dll>
PersonaePatcher.Out = s => Console.WriteLine(s);
return PersonaePatcher.Run(args[0], args[1], args[2], null);
