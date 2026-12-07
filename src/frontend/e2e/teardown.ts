import { execFileSync } from 'node:child_process';
export default function teardown() {
  execFileSync('pwsh', ['-NoProfile', '-File', '../../scripts/development/Cleanup-E2E.ps1'], {
    stdio: 'inherit',
  });
}
