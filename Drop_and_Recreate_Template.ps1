<#
.SYNOPSIS
    Rebuilds and reinstalls the Event Driven Architecture `dotnet new` template locally.

.DESCRIPTION
    Use this during template development to make sure `dotnet new` runs the latest local build:
      1. Lists the installed template packages.
      2. Uninstalls the EventDrivenArchitecture.Templates package.
      3. Deletes every subfolder of %USERPROFILE%\.templateengine to clear the template engine cache.
         This affects all installed templates, not just this one.
      4. Uninstalls any "folder install" of .\source.
      5. Packs template\EventDrivenArchitecture.Templates.csproj into .\artifacts.
      6. Installs the newest .nupkg found in .\artifacts.
      7. Prints the template's help (short name: vsca) so you can confirm the install worked.

    Uninstall steps print an error if there is nothing to uninstall; this is expected.

.NOTES
    Run from the repository root, since every path in the script is relative to it.
#>

echo ""
echo ""
echo "***************************"
echo "* List installed packages *"
echo "***************************"
dotnet new uninstall          # lists installed packages; note any EventDrivenArchitecture.Templates or ...\source entries

echo ""
echo ""
echo "*******************************************"
echo "* Uninstall previous Event Drive Architecture Template *"
echo "*******************************************"
dotnet new uninstall EventDrivenArchitecture.Template

echo ""
echo ""
echo "************************************************"
echo "* Empty $env:USERPROFILE\.templateengine *"
echo "************************************************"
Get-ChildItem "$env:USERPROFILE\.templateengine" -Directory | Remove-Item -Recurse -Force

echo ""
echo ""
echo "******************************************"
echo "* Uninstall any 'folder install' templates *"
echo "******************************************"
dotnet new uninstall "$PWD\source"   # only if a folder install is listed

echo ""
echo ""
echo "*********************************"
echo "* Packing Event Driven Architecture Template *"
echo "*********************************"
dotnet pack template/Vercuski.EventDriven.Templates.csproj -c Release -o artifacts

echo ""
echo ""
echo "************************"
echo "* Install new template *"
echo "************************"
dotnet new install (Get-ChildItem artifacts\Vercuski.EventDriven.Templates.*.nupkg | Sort-Object LastWriteTime | Select-Object -Last 1).FullName

echo ""
echo ""
echo "*************************************************************************************************"
echo "* Test if the new template is installed: you should see 'Event Driven Architecture Solution' *"
echo "*************************************************************************************************"
dotnet new eda --help   # should print the template's name and the common dotnet new options