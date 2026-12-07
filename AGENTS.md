# BEBIN ENTERPRISE development instructions

- Deliver the ERP in the documented phases. Keep implemented functionality connected to the real API and SQL Server; no mock business functionality or invented metrics.
- Run each phase's relevant build, security and workflow checks, correct critical failures, and update the phase report, schema/version documentation and PowerShell instructions.
- The owner requires every completed phase to be committed and pushed to `https://github.com/Bebin-Tech/Enterprise-ERP` before the next phase starts. Verify the remote branch contains the committed changes. Preserve existing history and do not force-push.
- Never commit `.env`, private/signing keys, certificate files, connection passwords, tokens, development caches or generated binaries. Stage reviewed source files and inspect staged changes before pushing.
- Keep tenant and platform authorization separate; do not weaken controls to make a workflow appear functional. Production deployment is a distinct action from pushing source to GitHub.
