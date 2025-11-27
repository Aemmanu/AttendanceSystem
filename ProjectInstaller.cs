using System.ComponentModel;
using System.Configuration.Install;
using System.ServiceProcess;

namespace RFIDBridgeService
{
    [RunInstaller(true)]
    public class ProjectInstaller : Installer
    {
        public ProjectInstaller()
        {
            ServiceProcessInstaller processInstaller = new ServiceProcessInstaller();
            ServiceInstaller serviceInstaller = new ServiceInstaller();

            // Service Account
            processInstaller.Account = ServiceAccount.LocalSystem;
            processInstaller.Password = null;
            processInstaller.Username = null;

            // Service Information
            serviceInstaller.ServiceName = "RFIDBridgeService";
            serviceInstaller.DisplayName = "RFID Bridge Service";
            serviceInstaller.Description = "Service for RFID communication between Arduino and MVC application";
            serviceInstaller.StartType = ServiceStartMode.Automatic;

            // IMPORTANT: Prevent Event Log creation
            serviceInstaller.ServicesDependedOn = new string[0];

            // Add to installers collection
            Installers.Add(processInstaller);
            Installers.Add(serviceInstaller);
        }

        // Override to prevent Event Log installation
        protected override void OnBeforeInstall(System.Collections.IDictionary savedState)
        {
            base.OnBeforeInstall(savedState);
        }

        protected override void OnBeforeUninstall(System.Collections.IDictionary savedState)
        {
            base.OnBeforeUninstall(savedState);
        }
    }
}