import { writeFile } from 'node:fs/promises';

// Run explicitly when reviewing dependency upgrades. No package code is executed.
const npm = [
  'react', 'react-dom', 'react-router-dom', '@tanstack/react-query', 'axios',
  'recharts', 'react-hook-form', 'zod', '@hookform/resolvers', 'lucide-react',
  'vite', '@vitejs/plugin-react', 'typescript', 'tailwindcss', '@tailwindcss/vite',
  '@types/react', '@types/react-dom', '@types/node', 'vitest', 'jsdom',
  '@testing-library/react', '@testing-library/jest-dom', '@testing-library/user-event',
  'eslint', '@eslint/js', 'typescript-eslint', 'eslint-plugin-react-hooks',
  'eslint-plugin-react-refresh', 'globals', '@playwright/test',
];
const nuget = [
  'Microsoft.EntityFrameworkCore.SqlServer', 'Microsoft.EntityFrameworkCore.Design',
  'Microsoft.AspNetCore.OpenApi', 'Microsoft.AspNetCore.Mvc.Testing',
  'Microsoft.Extensions.Hosting', 'Microsoft.Extensions.Configuration.Abstractions',
  'FluentValidation', 'FluentValidation.DependencyInjectionExtensions',
  'Serilog.AspNetCore', 'Serilog.Sinks.Console', 'Microsoft.NET.Test.Sdk',
  'xunit', 'xunit.runner.visualstudio', 'Swashbuckle.AspNetCore.SwaggerUI',
  'dotnet-ef',
];
async function get(url) {
  const response = await fetch(url, { signal: AbortSignal.timeout(30000) });
  if (!response.ok) throw new Error(`${response.status} fetching ${url}`);
  return response.json();
}
const npmEntries = await Promise.all(npm.map(async name => {
  const data = await get(`https://registry.npmjs.org/${encodeURIComponent(name)}/latest`);
  return [name, { version: data.version, engines: data.engines, peerDependencies: data.peerDependencies }];
}));
const nugetEntries = await Promise.all(nuget.map(async name => {
  const data = await get(`https://api.nuget.org/v3-flatcontainer/${name.toLowerCase()}/index.json`);
  const versions = data.versions.filter(version => !version.includes('-'));
  return [name, versions.at(-1)];
}));
const result = { checkedAt: new Date().toISOString(), npm: Object.fromEntries(npmEntries), nuget: Object.fromEntries(nugetEntries) };
await writeFile('docs/dependency-resolution.json', `${JSON.stringify(result, null, 2)}\n`);
console.log(JSON.stringify(result, null, 2));
