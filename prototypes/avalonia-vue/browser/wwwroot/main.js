import { dotnet } from './_framework/dotnet.js'
const runtime = await dotnet.withApplicationArgumentsFromQuery().create();
await runtime.runMain(); // sans tableau : garde les arguments ?arg=… de l'URL
