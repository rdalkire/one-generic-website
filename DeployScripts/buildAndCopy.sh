#!/bin/bash

# 0. As you can see this is a bash shell script.  So if you're doing this from 
#    Windows, you'll need to use WSL or the like
# 1. Copy this file to someplace outside the source code directory
# 2. Update the values below with your own particulars
# 3. Run it

app_directory='/some_parent_directory_path/some_application'

parent_of_publish_dir='/some_parent_directory_path/some_application/bin/Release/net6.0'

target_location='some_user@some_server:~/some/staging/directory'



echo "buildAndCopy.sh running on $(date)"

cd $app_directory
echo "New working directory: $(pwd)"

dotnet publish -c Release

cd $parent_of_publish_dir
echo "New working directory: $(pwd)"

scp -rC publish/ $target_location
