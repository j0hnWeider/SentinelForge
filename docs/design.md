# Design and threat model

## Decision 001. Verify the complete file set

A release can change when a file is added or removed, even if every remaining checksum matches. Compare both sets of names and the content hashes of common files. SHA-256 is provided by the .NET cryptography library. Streaming each file bounds memory use independently of artifact size. Sorting names with ordinal comparison makes manifests reproducible across platforms.

## Data flow

1. A trusted builder stages 1 to 4096 regular files in an isolated directory.
2. The CLI hashes each file and emits a UTF-8 manifest without BOM. Each line has 64 hexadecimal digits, two spaces and the file name. The reader accepts LF or CRLF and a maximum manifest size of 1 MiB.
3. A release approver binds the manifest to the intended release in a separate protected store.
4. The deployment worker obtains that manifest independently, hashes the candidate files and checks the exit code. Manifest names are lookup keys only. The verifier opens files discovered in the staging directory.
5. Deploy the exact verified snapshot. Preserve the JSON as restricted evidence.

## Boundaries and failure modes

| Risk | Control or operator responsibility |
| --- | --- |
| Changed contents, missing files or additions | Verification returns 1 and lists the differences. |
| Ambiguous names | Names are case sensitive. Reject case collisions, reserved Windows device names, trailing dots and paths. Names match `[A-Za-z0-9_][A-Za-z0-9_.-]{0,119}`. |
| Unsupported inputs | Reject directory entries, symbolic links, reparse points and invalid or duplicate manifest entries. Use regular files only. |
| Substituted manifest or verifier | Protect both separately. A checksum alone cannot authenticate the publisher or prevent rollback. |
| Concurrent writes, hard links or special files | Supply an immutable, isolated staging directory with trusted parent paths and regular files only. The CLI does not sandbox the filesystem or prevent races. Apply job timeouts and size quotas. |
| Disclosure | Reports contain file names. The CLI omits file contents, absolute paths and exception details from diagnostics. |

Only file names and primary file contents are covered. Permissions, timestamps, alternate data streams, dependencies and runtime behavior are outside this check. A matching artifact can still contain defects.

## Verification

Python tests invoke the compiled CLI as a separate process, compare hashes with hashlib and check rejection paths. CI also runs the published CLI against its own build as a packaging smoke test. A release approval requires an independent baseline.
