
pipeline {
    agent { label 'chatapp-agent' }

    options {
        timestamps()
        disableConcurrentBuilds()
    }

    stages {
        stage('Checkout') {
            steps {
                checkout scm
            }
        }

        stage('Verify Environment') {
            steps {
                sh '''
                    set -eu
                    echo "Agent: $(hostname)"
                    dotnet --version
                    dotnet --info
                '''
            }
        }

        stage('Restore') {
            steps {
                sh '''
                    dotnet restore ChatApp.Api/ChatApp.Api.csproj
                '''
            }
        }

        stage('Build') {
            steps {
                sh '''
                    dotnet build ChatApp.Api/ChatApp.Api.csproj \
                        --configuration Release \
                        --no-restore
                '''
            }
        }

        stage('Test') {
            steps {
                sh '''
                    dotnet test ChatApp.Api/ChatApp.Api.csproj \
                        --configuration Release \
                        --no-build \
                        --no-restore
                '''
            }
        }

        stage('Publish') {
            steps {
                sh '''
                    dotnet publish ChatApp.Api/ChatApp.Api.csproj \
                        --configuration Release \
                        --no-build \
                        --no-restore \
                        --output "$WORKSPACE/publish"

                    test -s "$WORKSPACE/publish/ChatApp.Api.dll"
                    ls -lh "$WORKSPACE/publish"
                '''
            }
        }
    }

    post {
        success {
            echo 'ChatApp CI completed successfully.'
        }
        failure {
            echo 'ChatApp CI failed. Check the failed stage.'
        }
        always {
            echo 'CI pipeline finished.'
        }
    }
}
