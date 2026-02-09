using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Azure.Identity;
using Azure.Lib.Interfaces;
using Azure.Lib.Models;
using Azure.Storage.Files.DataLake;
using Azure.Storage.Files.DataLake.Models;

namespace Azure.Lib.Services;

public class AzureDataLakeStorageGen2Client : IAzureDataLakeStorageGen2Client
{
    private readonly int _parallelThreshold = 5;
    private readonly int _maxDegreeOfParallelism = 8;

    private readonly string _defaultDfsUriFormat = "https://{0}.dfs.core.windows.net";

    public AzureDataLakeStorageGen2Client()
    {
    }
 
    public AzureStorageContext GetStorageContext(string tenantId, string clientId, string clientSecret, string storageAccountName, string containerName)
    {
        // Validate parameters
        if (string.IsNullOrEmpty(tenantId))
            throw new ArgumentNullException(nameof(tenantId));
        if (string.IsNullOrEmpty(clientId))
            throw new ArgumentNullException(nameof(clientId));
        if (string.IsNullOrEmpty(clientSecret))
            throw new ArgumentNullException(nameof(clientSecret));
        if (string.IsNullOrEmpty(storageAccountName))
            throw new ArgumentNullException(nameof(storageAccountName));
        if (string.IsNullOrEmpty(containerName))
            throw new ArgumentNullException(nameof(containerName));

        AzureStorageContext storageContext = new AzureStorageContext
        {
            ClientSecretCredential = new ClientSecretCredential(tenantId, clientId, clientSecret, new TokenCredentialOptions())
        };

        string dfsUri = string.Format(_defaultDfsUriFormat, storageAccountName);
        storageContext.DataLakeServiceClient = new DataLakeServiceClient(new Uri(dfsUri), storageContext.ClientSecretCredential);
        storageContext.DataLakeFileSystemClient = storageContext.DataLakeServiceClient.GetFileSystemClient(containerName);
        
        return storageContext;
    }


    public async Task CopyDirectoryAsync(AzureStorageContext sourceStorageContext, AzureStorageContext destinationStorageContext, string sourceDirectoryPath, string destinationDirectoryPath, bool deleteSource = false, bool deleteDestinationFirst = false)
    {
        if (sourceStorageContext == null || sourceStorageContext.DataLakeFileSystemClient == null)
            throw new ArgumentNullException(nameof(sourceStorageContext));
        if (destinationStorageContext == null || destinationStorageContext.DataLakeFileSystemClient == null)
            throw new ArgumentNullException(nameof(destinationStorageContext));
        if (string.IsNullOrEmpty(sourceDirectoryPath))
            throw new ArgumentNullException(nameof(sourceDirectoryPath));
        if (string.IsNullOrEmpty(destinationDirectoryPath))
            throw new ArgumentNullException(nameof(destinationDirectoryPath));

        DataLakeDirectoryClient sourceDataLakeDirectoryClient = sourceStorageContext.DataLakeFileSystemClient.GetDirectoryClient(sourceDirectoryPath);
        DataLakeDirectoryClient destinationDataLakeDirectoryClient = destinationStorageContext.DataLakeFileSystemClient.GetDirectoryClient(destinationDirectoryPath);

        if (deleteDestinationFirst)
            await destinationDataLakeDirectoryClient.DeleteIfExistsAsync(true);

        var paths = sourceDataLakeDirectoryClient.GetPaths(new DataLakeGetPathsOptions { Recursive = true });

        if (paths.Count() > _parallelThreshold)
        {
            await Parallel.ForEachAsync(paths, new ParallelOptions { MaxDegreeOfParallelism = _maxDegreeOfParallelism }, async (pathItem, cancellationToken) =>
            {
                await CopyItemAsync(sourceStorageContext, destinationStorageContext, sourceDirectoryPath, destinationDirectoryPath, pathItem);
            });
        }
        else
        {
            foreach (var pathItem in paths)
            {
                await CopyItemAsync(sourceStorageContext, destinationStorageContext, sourceDirectoryPath, destinationDirectoryPath, pathItem);
            }
        }

        if (deleteSource)
            await sourceDataLakeDirectoryClient.DeleteIfExistsAsync(true);
    }

    /// <summary>
    /// Copies a single item (file) from source to destination.
    /// </summary>
    /// <param name="sourceStorageContext">Source storage context.</param>
    /// <param name="destinationStorageContext">Destination storage context.</param>
    /// <param name="sourceDirectoryPath">Source directory path.</param>
    /// <param name="destinationDirectoryPath">Destination directory path.</param>
    /// <param name="pathItem">The path item to copy.</param>
    private async Task CopyItemAsync(AzureStorageContext sourceStorageContext, AzureStorageContext destinationStorageContext, string sourceDirectoryPath, string destinationDirectoryPath, PathItem pathItem)
    {
        if (pathItem.IsDirectory ?? false)
            return;
        
        string filename = pathItem.Name.Substring(pathItem.Name.LastIndexOf("/") + 1);

        // Get relative path from sourceDirectoryPath
        string relativePath = pathItem.Name.Substring(sourceDirectoryPath.Length).TrimStart('/');
        string sourceFilepath = pathItem.Name.Substring(0, pathItem.Name.LastIndexOf("/"));
        
        // Get destination filepath - handle case where file is directly in the directory
        int lastSlashIndex = relativePath.LastIndexOf('/');
        string destinationFilepath = lastSlashIndex >= 0 
            ? Path.Combine(destinationDirectoryPath, relativePath.Substring(0, lastSlashIndex))
            : destinationDirectoryPath;

        //Source
        DataLakeDirectoryClient sourceItemDataLakeDirectoryClient = sourceStorageContext.DataLakeFileSystemClient!.GetDirectoryClient(sourceFilepath);
        DataLakeFileClient sourceItemDataLakeFileClient = sourceItemDataLakeDirectoryClient.GetFileClient(filename);

        //Destination
        DataLakeDirectoryClient destinationItemDataLakeDirectoryClient = destinationStorageContext.DataLakeFileSystemClient!.GetDirectoryClient(destinationFilepath);

        using (Stream stream = await sourceItemDataLakeFileClient.OpenReadAsync())
        {
            // If the source stream is empty, create a 0-byte file on the destination
            if (stream.Length == 0)
                _ = await destinationItemDataLakeDirectoryClient.CreateFileAsync(filename);
            else
            {
                // Make sure the stream is positioned at the beginning before uploading
                stream.Seek(0, SeekOrigin.Begin);

                DataLakeFileClient destinationDataLakeFileClient = destinationItemDataLakeDirectoryClient.GetFileClient(filename);
                await destinationDataLakeFileClient.UploadAsync(stream, true);
            }
        }
    }

    public async Task DeleteDirectoryAsync(AzureStorageContext storageContext, string directoryPath)
    {
        if (storageContext == null || storageContext.DataLakeFileSystemClient == null)
            throw new ArgumentNullException(nameof(storageContext));
        if (string.IsNullOrEmpty(directoryPath))
            throw new ArgumentNullException(nameof(directoryPath));

        DataLakeDirectoryClient dataLakeDirectoryClient = storageContext.DataLakeFileSystemClient.GetDirectoryClient(directoryPath);
        await dataLakeDirectoryClient.DeleteIfExistsAsync(true);
    }

    public async Task DownloadDirectoryAsync(AzureStorageContext storageContext, string directoryPath, string localDirectoryPath)
    {
        if (storageContext == null || storageContext.DataLakeFileSystemClient == null)
            throw new ArgumentNullException(nameof(storageContext));
        if (string.IsNullOrEmpty(directoryPath))
            throw new ArgumentNullException(nameof(directoryPath));
        if (string.IsNullOrEmpty(localDirectoryPath))
            throw new ArgumentNullException(nameof(localDirectoryPath));

        if (!Directory.Exists(localDirectoryPath))
            Directory.CreateDirectory(localDirectoryPath);
            
        DataLakeDirectoryClient directoryClient = storageContext.DataLakeFileSystemClient.GetDirectoryClient(directoryPath);

        await foreach (PathItem item in directoryClient.GetPathsAsync(new DataLakeGetPathsOptions { Recursive = true }))
        {
            if (!(item.IsDirectory ?? false))  // It's a file
            {
                // Get relative path from directoryPath
                string relativePath = item.Name.Substring(directoryPath.Length).TrimStart('/');
                string localFilepath = Path.Combine(localDirectoryPath, relativePath.Replace("/", Path.DirectorySeparatorChar.ToString()));

                // Create parent directory if needed
                if (!Directory.Exists(localFilepath))
                    Directory.CreateDirectory(localFilepath);
                
                DataLakeFileClient fileClient = directoryClient.GetFileClient(relativePath);
                using (FileStream fs = File.OpenWrite(localFilepath))
                    await fileClient.ReadToAsync(fs);
            }
        }
    }

    public async Task DownloadFileAsync(AzureStorageContext storageContext, string directoryPath, string filename, string localFilepath)
    {
        if (storageContext == null || storageContext.DataLakeFileSystemClient == null)
            throw new ArgumentNullException(nameof(storageContext));
        if (string.IsNullOrEmpty(directoryPath))
            throw new ArgumentNullException(nameof(directoryPath));
        if (string.IsNullOrEmpty(filename))
            throw new ArgumentNullException(nameof(filename));
        if (string.IsNullOrEmpty(localFilepath))
            throw new ArgumentNullException(nameof(localFilepath));

        // Create parent directory
        string? parentDir = Path.GetDirectoryName(localFilepath);
        if (!string.IsNullOrEmpty(parentDir) && !Directory.Exists(parentDir))
            Directory.CreateDirectory(parentDir);
                
        DataLakeDirectoryClient directoryClient = storageContext.DataLakeFileSystemClient.GetDirectoryClient(directoryPath);
        DataLakeFileClient fileClient = directoryClient.GetFileClient(filename);

        if (!await fileClient.ExistsAsync())
            throw new FileNotFoundException($"The file '{filename}' does not exist in directory '{directoryPath}'.");

        using (FileStream fs = File.OpenWrite(localFilepath))
            await fileClient.ReadToAsync(fs);
    }

    public async Task<bool> DataExistsAsync(AzureStorageContext storageContext, string path)
    {
        if (storageContext == null || storageContext.DataLakeFileSystemClient == null)
            throw new ArgumentNullException(nameof(storageContext));
        if (string.IsNullOrEmpty(path))
            throw new ArgumentNullException(nameof(path));

        var paths = storageContext.DataLakeFileSystemClient.GetPathsAsync(new DataLakeGetPathsOptions { Recursive = true, Path = path });

        await foreach (var p in paths)
            if(p.IsDirectory == false)
                return true;

        return false;
    }

    public async Task<(string sha256Checksum, long sizeInBytes, List<string> filepaths)> GetDirectoryInfoAsync(AzureStorageContext storageContext, string directoryPath)
    {
        if (storageContext == null || storageContext.DataLakeFileSystemClient == null)
            throw new ArgumentNullException(nameof(storageContext));
        if (string.IsNullOrEmpty(directoryPath))
            throw new ArgumentNullException(nameof(directoryPath));

        DataLakeDirectoryClient directoryClient = storageContext.DataLakeFileSystemClient.GetDirectoryClient(directoryPath);

        // Check if directory exists before attempting to get paths
        if (!await directoryClient.ExistsAsync())
            return (string.Empty, 0, new List<string>());

        var paths = directoryClient.GetPaths(new DataLakeGetPathsOptions { Recursive = true });

        //If no files found, return empty result. Ignore files starting with _
        if (!paths.Any())
            return (string.Empty, 0, new List<string>());

        ConcurrentBag<(string item, byte[] value)> hashValues = new ConcurrentBag<(string item, byte[] hash)>();
        ConcurrentBag<long> fileSizeInBytes = new ConcurrentBag<long>();
        ConcurrentBag<string> filepaths = new ConcurrentBag<string>();

        if (paths.Count() > _parallelThreshold)
        {
            await Parallel.ForEachAsync(paths, new ParallelOptions { MaxDegreeOfParallelism = _maxDegreeOfParallelism }, async (pathItem, cancellationToken) =>
            {
                await GetItemInfoAsync(storageContext, hashValues, fileSizeInBytes, filepaths, pathItem);
            });
        }
        else
        {
            foreach (var pathItem in paths)
            {
                await GetItemInfoAsync(storageContext, hashValues, fileSizeInBytes, filepaths, pathItem);
            }
        }
        
        //There is no data files, only files starting with _ and or empty directories
        if (!filepaths.Any())
            return (string.Empty, 0, new List<string>());

        return (GetSHA256ChecksumFromHashValues(hashValues.ToList()), fileSizeInBytes.Sum(), filepaths.ToList());
    }

    /// <summary>
    /// Generates a SHA256 checksum from a list of hash values.
    /// </summary>
    /// <param name="hashValues">List of tuples containing item names and their corresponding hash byte arrays.</param>
    /// <returns>SHA256 checksum as a hexadecimal string.</returns>
    /// <exception cref="ArgumentException">Thrown when hashValues is null or empty.</exception>
    public static string GetSHA256ChecksumFromHashValues(List<(string item, byte[] value)> hashValues)
    {
        if (hashValues == null || hashValues.Count == 0)
            throw new ArgumentException("Hash values cannot be null or empty", nameof(hashValues));
    
        hashValues.Sort((x, y) => string.Compare(x.item, y.item));

        var combined = new List<byte>();
        foreach (var hashValue in hashValues)
            combined.AddRange(hashValue.value);

        byte[] hashValueCombined = combined.ToArray();

        var stringBuilder = new StringBuilder();

        using (SHA256 sha256Hash = SHA256.Create())
        {
            byte[] hashValueFinal = (hashValues.Count() > 1) 
                ? sha256Hash.ComputeHash(hashValueCombined) 
                : hashValueCombined;

            for (int i = 0; i < hashValueFinal.Length; i++)
                stringBuilder.Append(hashValueFinal[i].ToString("x2"));
        }
        return stringBuilder.ToString();
    }

    /// <summary>
    /// Gets item info such as hash and size for a given path item.
    /// </summary>
    /// <param name="storageContext">Storage context containing Azure credentials and other relevant information</param>
    /// <param name="hashValues">Concurrent bag to store hash values of items</param>
    /// <param name="fileSizeInBytes">Concurrent bag to store file sizes in bytes</param>
    /// <param name="filepaths">Concurrent bag to store file paths</param>
    /// <param name="pathItem">The path item to process</param>
    private async Task GetItemInfoAsync(AzureStorageContext storageContext, ConcurrentBag<(string item, byte[] value)> hashValues, ConcurrentBag<long> fileSizeInBytes, ConcurrentBag<string> filepaths, PathItem pathItem)
    {
        if (pathItem.IsDirectory ?? false)
            return;

        int lastSlashIndex = pathItem.Name.LastIndexOf("/");
        string itemFilepath = pathItem.Name.Substring(0, lastSlashIndex);
        string itemFilename = pathItem.Name.Substring(lastSlashIndex + 1);

        if (itemFilename.StartsWith("_")) //Don't checksum files starting with _
            return;

        filepaths.Add(pathItem.Name);

        //if path itemFilepath == filepath then use directoryClient, else create new directoryClient 
        DataLakeDirectoryClient itemDirectoryClient = storageContext.DataLakeFileSystemClient!.GetDirectoryClient(itemFilepath);
        DataLakeFileClient itemDataLakeFileClient = itemDirectoryClient.GetFileClient(itemFilename);

        using (SHA256 sha256Hash = SHA256.Create())
        {
            using (Stream stream = await itemDataLakeFileClient.OpenReadAsync())
            {
                hashValues.Add((pathItem.Name, sha256Hash.ComputeHash(stream)));
                fileSizeInBytes.Add(stream.Length);
            }
        }
    }

    /// <summary>
    /// Checks if the specified directory exists, and creates it if it does not.
    /// </summary>
    /// <param name="storageContext">Storage context containing Azure credentials and other relevant information</param>
    /// <param name="directoryPath">The path of the directory to check or create</param>
    /// <returns>A task representing the asynchronous operation</returns>
    /// <exception cref="ArgumentNullException"></exception>
    private async Task EnsureDirectoryExistsAsync(AzureStorageContext storageContext, string directoryPath)
    {
        if (storageContext == null || storageContext.DataLakeFileSystemClient == null)
            throw new ArgumentNullException(nameof(storageContext));
        if (string.IsNullOrEmpty(directoryPath))
            throw new ArgumentNullException(nameof(directoryPath));

        DataLakeDirectoryClient directoryClient = storageContext.DataLakeFileSystemClient.GetDirectoryClient(directoryPath);
        await directoryClient.CreateIfNotExistsAsync();
    }

    public async Task MoveDirectoryAsync(AzureStorageContext storageContext, string sourceDirectoryPath, string destinationDirectoryPath, bool deleteDestinationFirst = false)
    {
        if (storageContext == null || storageContext.DataLakeFileSystemClient == null)
            throw new ArgumentNullException(nameof(storageContext));
        if (string.IsNullOrEmpty(sourceDirectoryPath))
            throw new ArgumentNullException(nameof(sourceDirectoryPath));
        if (string.IsNullOrEmpty(destinationDirectoryPath))
            throw new ArgumentNullException(nameof(destinationDirectoryPath));

        //Delete destination path
        if (deleteDestinationFirst)
        {
            DataLakeDirectoryClient destinationDirectoryClient = storageContext.DataLakeFileSystemClient.GetDirectoryClient(destinationDirectoryPath);
            await destinationDirectoryClient.DeleteIfExistsAsync(true);
        }

        //Ensure destination path exists
        await EnsureDirectoryExistsAsync(storageContext, destinationDirectoryPath);

        //Rename source path
        DataLakeDirectoryClient sourceDirectoryClient = storageContext.DataLakeFileSystemClient.GetDirectoryClient(sourceDirectoryPath);
        await sourceDirectoryClient.RenameAsync(destinationDirectoryPath);

        //Delete source if still exists
        DataLakeDirectoryClient oldDirectoryClient = storageContext.DataLakeFileSystemClient.GetDirectoryClient(sourceDirectoryPath);
        await oldDirectoryClient.DeleteIfExistsAsync(true);
    }

    public async Task UploadFileAsync(AzureStorageContext storageContext, string directoryPath, string filename, Stream content, bool overwrite = false)
    {
        if (storageContext == null || storageContext.DataLakeFileSystemClient == null)
            throw new ArgumentNullException(nameof(storageContext));
        if (string.IsNullOrEmpty(directoryPath))
            throw new ArgumentNullException(nameof(directoryPath));
        if (string.IsNullOrEmpty(filename))
            throw new ArgumentNullException(nameof(filename));
        if (content == null)
            throw new ArgumentNullException(nameof(content));
        
        DataLakeDirectoryClient directoryClient = storageContext.DataLakeFileSystemClient.GetDirectoryClient(directoryPath);
        await UploadFileAsync(directoryClient, filename, content, overwrite);
    }

    public async Task UploadFileAsync(AzureStorageContext storageContext, string directoryPath, string localFilepath, bool overwrite = false)
    {
        if (storageContext == null || storageContext.DataLakeFileSystemClient == null)
            throw new ArgumentNullException(nameof(storageContext));
        if (string.IsNullOrEmpty(directoryPath))
            throw new ArgumentNullException(nameof(directoryPath));
        if (string.IsNullOrEmpty(localFilepath))
            throw new ArgumentNullException(nameof(localFilepath));

        if (!File.Exists(localFilepath))
            throw new FileNotFoundException($"The file '{localFilepath}' does not exist.");

        using (FileStream stream = File.OpenRead(localFilepath))
        {
            await UploadFileAsync(storageContext, directoryPath, Path.GetFileName(localFilepath), stream, overwrite);
        }
    }

    public async Task UploadDirectoryAsync(AzureStorageContext storageContext, string directoryPath, string localDirectoryPath, bool overwrite = false, bool deleteDestinationFirst = false)
    {
        if (storageContext == null || storageContext.DataLakeFileSystemClient == null)
            throw new ArgumentNullException(nameof(storageContext));
        if (string.IsNullOrEmpty(directoryPath))
            throw new ArgumentNullException(nameof(directoryPath));
        if (string.IsNullOrEmpty(localDirectoryPath))
            throw new ArgumentNullException(nameof(localDirectoryPath));

        if (!Directory.Exists(localDirectoryPath))
            throw new DirectoryNotFoundException($"The directory '{localDirectoryPath}' does not exist.");

        directoryPath = $"{directoryPath}/{new DirectoryInfo(localDirectoryPath).Name}";
        DataLakeDirectoryClient directoryClient = storageContext.DataLakeFileSystemClient.GetDirectoryClient(directoryPath);

        if (deleteDestinationFirst)
            _ = await directoryClient.DeleteIfExistsAsync(true);

        // Upload files in the directory
        List<string> files = Directory.GetFiles(localDirectoryPath).ToList();

        if (files.Count > _parallelThreshold)
        {
            await Parallel.ForEachAsync(files, 
                new ParallelOptions { MaxDegreeOfParallelism = _maxDegreeOfParallelism },
                async (file, cancellationToken) =>
            {
                await UploadFileAsync(directoryClient, file, overwrite);
            });
        }
        else
        {
            foreach (string file in files)
                await UploadFileAsync(directoryClient, file, overwrite);
        }

        // Upload sub directories in the directory
        foreach (string subDirectory in Directory.GetDirectories(localDirectoryPath))
            await UploadDirectoryAsync(storageContext, directoryPath, subDirectory);
    }

    /// <summary>
    /// Uploads a local file to the specified directory client.
    /// </summary>
    /// <param name="directoryClient">DataLakeDirectoryClient representing the target directory.</param>
    /// <param name="localFilepath">Local file path of the file to be uploaded.</param>
    /// <param name="overwrite">Indicates whether to overwrite the file if it already exists.</param>
    /// <returns></returns>
    private async Task UploadFileAsync(DataLakeDirectoryClient directoryClient, string localFilepath, bool overwrite = false)
    {
        using (FileStream stream = File.OpenRead(localFilepath))
        {
            await UploadFileAsync(directoryClient, Path.GetFileName(localFilepath), stream, overwrite);
        }
    }

    /// <summary>
    /// Uploads a file to the specified directory client.
    /// </summary>
    /// <param name="directoryClient">DataLakeDirectoryClient representing the target directory.</param>
    /// <param name="filename">Filename of the file to upload.</param>
    /// <param name="content">Stream containing the file content to upload.</param>
    private async Task UploadFileAsync(DataLakeDirectoryClient directoryClient, string filename, Stream content, bool overwrite = false)
    {
        DataLakeFileClient dataLakeFileClient = directoryClient.GetFileClient(filename);

        if (content.Length == 0)
            _ = await directoryClient.CreateFileAsync(filename);
        else
        {
            // Make sure the stream is positioned at the beginning before uploading
            content.Seek(0, SeekOrigin.Begin);
            await dataLakeFileClient.UploadAsync(content, overwrite);
        }
    }
}
