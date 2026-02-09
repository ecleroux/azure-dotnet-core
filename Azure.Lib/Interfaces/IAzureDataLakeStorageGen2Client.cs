using Azure.Lib.Models;

namespace Azure.Lib.Interfaces;

public interface IAzureDataLakeStorageGen2Client
{
    
    #region Authentication

    /// <summary>
    /// Creates an <see cref="AzureStorageContext"/> containing Azure credentials and other relevant information based on the provided parameters.
    /// </summary>
    /// <param name="tenantId">Azure Active Directory tenant ID</param>
    /// <param name="clientId">Azure Active Directory application (client) ID</param>
    /// <param name="clientSecret">Azure Active Directory application client secret</param>    
    /// <param name="storageAccountName">Name of the Azure Storage account</param>
    /// <param name="containerName">Name of the container within the Azure Storage account</param>
    /// <returns>An <see cref="AzureStorageContext"/> containing Azure credentials and other relevant information</returns>
    public AzureStorageContext GetStorageContext(string tenantId, string clientId, string clientSecret, string storageAccountName, string containerName);

    #endregion

    #region Data Operations

    /// <summary>
    /// Copies a directory from a source Azure Data Lake Storage Gen2 to a destination Azure Data Lake Storage Gen2.
    /// </summary>
    /// <param name="sourceStorageContext">Storage context containing Azure credentials and other relevant information for the source</param>
    /// <param name="destinationStorageContext">Storage context containing Azure credentials and other relevant information for the destination</param>
    /// <param name="sourceDirectoryPath">Path of the source directory to copy</param>
    /// <param name="destinationDirectoryPath">Path of the destination directory</param>
    /// <param name="deleteSource">Indicates whether to delete the source directory after copying</param>
    /// <param name="deleteDestinationFirst">Indicates whether to delete the destination directory before copying</param>
    /// <remarks>
    /// <para><strong>WARNING:</strong> When <c>deleteDestinationFirst</c> is set to true, 
    /// all content in the destination directory will be permanently deleted before the operation begins.</para>
    /// </remarks>
    Task CopyDirectoryAsync(AzureStorageContext sourceStorageContext, AzureStorageContext destinationStorageContext, string sourceDirectoryPath, string destinationDirectoryPath, bool deleteSource = false, bool deleteDestinationFirst = false);

    /// <summary>
    /// Moves a directory within Azure Data Lake Storage Gen2.
    /// </summary>
    /// <param name="storageContext">Storage context containing Azure credentials and other relevant information</param>
    /// <param name="sourceDirectoryPath">Path of the source directory to move</param>
    /// <param name="destinationDirectoryPath">Path of the destination directory</param>
    /// <param name="deleteDestinationFirst">Indicates whether to delete the destination directory before moving</param>
    /// <remarks>
    /// <para><strong>NOTE:</strong> This method includes automatic cleanup to remove any empty source directory 
    /// that may be left behind by Azure Data Lake Storage Gen2 after the rename operation.</para>
    /// <para><strong>WARNING:</strong> When <c>deleteDestinationFirst</c> is set to true, 
    /// all content in the destination directory will be permanently deleted before the operation begins.</para>
    /// </remarks>
    Task MoveDirectoryAsync(AzureStorageContext storageContext, string sourceDirectoryPath, string destinationDirectoryPath, bool deleteDestinationFirst = false);

    /// <summary>
    /// Uploads a file to Azure Data Lake Storage Gen2.
    /// </summary>
    /// <param name="storageContext">Storage context containing Azure credentials and other relevant information</param>
    /// <param name="directoryPath">Path of the directory to upload the file to</param>
    /// <param name="filename">Name of the file to upload</param>
    /// <param name="content">Content stream of the file to upload</param>
    /// <param name="overwrite">Indicates whether to overwrite the file if it already exists</param>
    Task UploadFileAsync(AzureStorageContext storageContext, string directoryPath, string filename, Stream content, bool overwrite = false);

    /// <summary>
    /// Uploads a file to Azure Data Lake Storage Gen2.
    /// </summary>
    /// <param name="storageContext">Storage context containing Azure credentials and other relevant information</param>
    /// <param name="directoryPath">Path of the directory to upload the file to</param>
    /// <param name="localFilepath">Local file path of the file to be uploaded</param>
    /// <param name="overwrite">Indicates whether to overwrite the file if it already exists</param>
    Task UploadFileAsync(AzureStorageContext storageContext, string directoryPath, string localFilepath, bool overwrite = false);

    /// <summary>
    /// Uploads a directory to Azure Data Lake Storage Gen2. Note it will upload the directory folder itself as a sub folder. Example: uploading "C:\Data\Files" to path "logs/" will create "logs/Files/" in ADLS Gen2.
    /// </summary>
    /// <param name="storageContext">Storage context containing Azure credentials and other relevant information</param>
    /// <param name="directoryPath">Path of the directory to upload the files to</param>
    /// <param name="localDirectoryPath">Local directory path of the directory to be uploaded</param>
    /// <param name="overwrite">Indicates whether to overwrite files if they already exist</param>
    /// <param name="deleteDestinationFirst">Indicates whether to delete the destination directory before uploading</param>
    Task UploadDirectoryAsync(AzureStorageContext storageContext, string directoryPath, string localDirectoryPath, bool overwrite = false, bool deleteDestinationFirst = false);

    /// <summary>
    /// Deletes a directory from Azure Data Lake Storage Gen2.
    /// </summary>
    /// <param name="storageContext">Storage context containing Azure credentials and other relevant information</param>
    /// <param name="directoryPath">Path of the directory to delete</param>
    Task DeleteDirectoryAsync(AzureStorageContext storageContext, string directoryPath);

    /// <summary>
    /// Will check if data exists at the specified path in Azure Data Lake Storage Gen2. If it's a directory, it checks for any files within the directory or sub directories.
    /// </summary>
    /// <param name="storageContext">Storage context containing Azure credentials and other relevant information</param>
    /// <param name="path">Path of the file or directory to check for existence</param>
    Task<bool> DataExistsAsync(AzureStorageContext storageContext, string path);

    /// <summary>
    /// Gets information about a directory in Azure Data Lake Storage Gen2, including SHA256 checksum, size in bytes, and list of file paths.
    /// </summary>
    /// <param name="storageContext">Storage context containing Azure credentials and other relevant information</param>
    /// <param name="directoryPath">Path of the directory to get information about</param>
    /// <returns>A tuple containing the SHA256 checksum, size in bytes, and list of file paths in the directory</returns>
    Task<(string sha256Checksum, long sizeInBytes, List<string> filepaths)> GetDirectoryInfoAsync(AzureStorageContext storageContext, string directoryPath);

    /// <summary>
    /// Downloads a directory from Azure Data Lake Storage Gen2 to a local directory.
    /// </summary>
    /// <param name="storageContext">Storage context containing Azure credentials and other relevant information</param>
    /// <param name="directoryPath">Path of the directory to download</param>
    /// <param name="localDirectoryPath">Local directory path where the downloaded directory will be saved</param>
    Task DownloadDirectoryAsync(AzureStorageContext storageContext, string directoryPath, string localDirectoryPath);

    /// <summary>
    /// Downloads a file from Azure Data Lake Storage Gen2 to a local file path.
    /// </summary>
    /// <param name="storageContext">Storage context containing Azure credentials and other relevant information</param>
    /// <param name="directoryPath">Path of the directory containing the file</param>
    /// <param name="filename">Name of the file to download</param>
    /// <param name="localFilepath">Full local file path where the downloaded file will be saved</param>
    Task DownloadFileAsync(AzureStorageContext storageContext, string directoryPath, string filename, string localFilepath);

    #endregion

}
