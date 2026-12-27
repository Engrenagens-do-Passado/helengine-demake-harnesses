# Helen of Code · Helengine Demake Harnesses

This repository contains the software used to assemble and review the channel’s programming. The production library, pending copy, approvals, credentials and recordings remain on the production machines.

| Component | Responsibility |
|---|---|
| [Station](station/Channel.csproj) | Schedule the channel and check the sequence of programs. |
| [Air](air/Air.csproj) | Prepare program data and visual comparisons from approved local material. |
| [Producer](producer/Studio.csproj) | Review editorial entries and their revisions. The [data model](producer/DeskBook.cs) defines the local desk file. |
| [Evidence](evidence/Evidence.csproj) | Inspect local evidence used by the production tools. |

## Local inputs

Use .NET 9 for the producer. Supply `producer/desk.json` as a local array of `Idea` records before building that project. Other projects reference local graphics, fonts, media and review files. The checkout alone cannot reproduce a broadcast.

The Windows producer test mode uses loopback and a dedicated Sweet Storage directory. The Linux producer reads `producer/addresses.local.json` under the production root. Its two string fields are `lan` and `tailnet`. Each must identify the expected private interface. Keep this file on the host alongside the private desk data. The endpoints retain their incoming network, host and session checks.

The local operations manual is kept as `README.local.md`. Deployments, access pairing and editorial approval are separate operator actions. A Git commit grants no editorial approval.
