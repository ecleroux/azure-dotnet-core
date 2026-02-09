using Azure.Identity;
using Azure.Storage.Files.DataLake;

namespace Azure.Lib.Models;

public class AzureStorageContext
{
    public ClientSecretCredential? ClientSecretCredential { get; set; }
    public DataLakeServiceClient? DataLakeServiceClient { get; set; }
    public DataLakeFileSystemClient? DataLakeFileSystemClient { get; set; }
}