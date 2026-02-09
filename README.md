# Azure.Lib

A .NET 8.0 library for streamlined Azure Data Lake Storage Gen2 operations.

## Overview

Azure.Lib provides a comprehensive client for interacting with Azure Data Lake Storage Gen2 (ADLS Gen2), offering simplified APIs for common storage operations including file/directory uploads, downloads, moves, copies, and deletions.

## Features

- **Authentication**: Service Principal (Client Secret) authentication support
- **Directory Operations**:
  - Copy directories between ADLS Gen2 accounts
  - Move directories within ADLS Gen2
  - Upload local directories to ADLS Gen2
  - Delete directories
  - Check for data existence
  - Get directory information with SHA256 checksums
- **File Operations**:
  - Upload files from streams or local paths
  - Download files
  - Overwrite and delete options
- **Performance**: Parallel processing support for large-scale operations

## Requirements

- .NET 8.0 or later
- Azure Storage account with Data Lake Storage Gen2 enabled

## Installation

Add the project reference to your solution:

```bash
dotnet add reference path/to/Azure.Lib/Azure.Lib.csproj
```

## Dependencies

- `Azure.Identity` (v1.17.1)
- `Azure.Storage.Files.DataLake` (v12.25.0)

## Usage

### Authentication

Create a storage context using your Azure credentials:

```csharp
using Azure.Lib.Interfaces;
using Azure.Lib.Services;

var client = new AzureDataLakeStorageGen2Client();

var storageContext = client.GetStorageContext(
    tenantId: "your-tenant-id",
    clientId: "your-client-id",
    clientSecret: "your-client-secret",
    storageAccountName: "your-storage-account",
    containerName: "your-container"
);
```

### Upload a File

```csharp
// From a stream
using var fileStream = File.OpenRead("path/to/local/file.txt");
await client.UploadFileAsync(
    storageContext: storageContext,
    directoryPath: "remote/directory",
    filename: "file.txt",
    content: fileStream,
    overwrite: true
);

// From a local file path
await client.UploadFileAsync(
    storageContext: storageContext,
    directoryPath: "remote/directory",
    localFilepath: "path/to/local/file.txt",
    overwrite: true
);
```

### Upload a Directory

```csharp
await client.UploadDirectoryAsync(
    storageContext: storageContext,
    directoryPath: "remote/path",
    localDirectoryPath: "C:\\Data\\Files",
    overwrite: true,
    deleteDestinationFirst: false
);
```

### Copy a Directory

```csharp
var sourceContext = client.GetStorageContext(/* source credentials */);
var destinationContext = client.GetStorageContext(/* destination credentials */);

await client.CopyDirectoryAsync(
    sourceStorageContext: sourceContext,
    destinationStorageContext: destinationContext,
    sourceDirectoryPath: "source/directory",
    destinationDirectoryPath: "destination/directory",
    deleteSource: false,
    deleteDestinationFirst: false
);
```

### Move a Directory

```csharp
await client.MoveDirectoryAsync(
    storageContext: storageContext,
    sourceDirectoryPath: "source/directory",
    destinationDirectoryPath: "destination/directory",
    deleteDestinationFirst: false
);
```

### Delete a Directory

```csharp
await client.DeleteDirectoryAsync(
    storageContext: storageContext,
    directoryPath: "directory/to/delete"
);
```

### Check if Data Exists

```csharp
bool exists = await client.DataExistsAsync(
    storageContext: storageContext,
    path: "directory/or/file/path"
);
```

### Get Directory Information

```csharp
var directoryInfo = await client.GetDirectoryInfoAsync(
    storageContext: storageContext,
    directoryPath: "directory/path"
);

Console.WriteLine($"SHA256: {directoryInfo.Sha256Checksum}");
Console.WriteLine($"Size: {directoryInfo.SizeInBytes} bytes");
Console.WriteLine($"Files: {string.Join(", ", directoryInfo.FilePaths)}");
```

## Configuration

The library uses the following default configuration:
- **Parallel Threshold**: 5 items (operations with more items use parallel processing)
- **Max Degree of Parallelism**: 8 concurrent operations

## Security

This library requires Azure credentials with appropriate permissions:
- Storage Blob Data Contributor or Storage Blob Data Owner role
- Properly configured Azure Active Directory application registration

**Important**: Never commit credentials to source control. Use Azure Key Vault, environment variables, or other secure credential management solutions.

## Build

```bash
dotnet build Azure.Lib.sln
```

## License

See [LICENSE](LICENSE) file for details.

## Contributing

Contributions are welcome! Please ensure all changes include appropriate tests and documentation.