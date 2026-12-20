# Windows Sandbox Testing

At times it is necessary to test under a clean environment to ensure things work as they should for users who may be installing on a clean system. Other times you may want to test without disturbing your actual machine settings. Windows Sandbox provides for a clean virtual environment to spin up and test with very little effort. Once testing is done, closing it will clean up and leave no traces. 

## Configuration

Included here is a basic configuration to enable this testing. The file vixen.template.wsb and the startup.bat in the scripts folder has the basics to spool up a windows sandbox. You will need to ensure you have Windows Sandbox enabled as a windows feature. There is a 
start-sandbox.ps1 in the sandbox folder. You can start it from the root of the Vixen code checkout. 

``` powershell 
.\sandbox\start-sandbox.ps1
```

The sandbox installs the same Visual C++, .NET Desktop and ASP.NET Core runtimes that the installer bundle declares, by running `Build/Verify-InstallerPrerequisites.ps1 -Install` against `src/Vixen.DeployBundle`. Each download is verified by size, SHA-512 and Microsoft signature before it runs, and changing a pin in the bundle changes the sandbox automatically.

To test the installer on a clean machine with no runtimes, use `-NoPrerequisites`. To also disable networking, so the installer cannot download its prerequisites, use `-NoNetwork` (which implies `-NoPrerequisites`).

``` powershell
.\sandbox\start-sandbox.ps1 -NoPrerequisites
.\sandbox\start-sandbox.ps1 -NoNetwork
```

If you are not familiar with windows sandbox or how to enable it, you can read about it at the links below. 

This file launches the sandbox and attempts to map in the folders where the installer builds in the source tree are created. They are located in \Release\Setup in folders for Test, Development, and Release depending on the type of build you create. See making local installer builds. [Vixen Installer Builds](..\Installer\README.md). It also opens the Add/Remove programs panel so you can see what is installed as the base and what happens when Vixen is installed. This also allows testing of the installer and uninstall as well. 

The script will work and set all paths correctly when launched from the root of the code repository as shown above. You can use it with any checkout path or worktrees. 

### Resources
[Windows Sandbox]("https://learn.microsoft.com/en-us/windows/security/application-security/application-isolation/windows-sandbox/windows-sandbox-overview")

[Windows Sandbox Configuration]("https://learn.microsoft.com/en-us/windows/security/application-security/application-isolation/windows-sandbox/windows-sandbox-configure-using-wsb-file")
