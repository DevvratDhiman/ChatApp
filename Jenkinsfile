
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
    echo "Execution user: $(whoami)"
    echo "HOME: $HOME"
    echo "PATH: $PATH"
    dotnet --version
    dotnet --info
    command -v dotnet
    command -v dotnet-sonarscanner || true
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
        
stage('Package & Archive Artifact') {
    steps {
        script {
            def commitSha = sh(
                script: 'git rev-parse --short=8 HEAD',
                returnStdout: true
            ).trim()

            env.ARTIFACT_NAME =
                "chatapp-backend-${env.BUILD_NUMBER}-${commitSha}.tar.gz"
        }

        sh '''
            set -eu

            test -f "$WORKSPACE/publish/ChatApp.Api.dll"

            tar -czf "$WORKSPACE/$ARTIFACT_NAME" \
                -C "$WORKSPACE/publish" .

            cd "$WORKSPACE"

            sha256sum "$ARTIFACT_NAME" \
                > "$ARTIFACT_NAME.sha256"

            echo "Artifact created:"
            ls -lh "$ARTIFACT_NAME" "$ARTIFACT_NAME.sha256"
        '''

        archiveArtifacts(
            artifacts: 'chatapp-backend-*.tar.gz,chatapp-backend-*.tar.gz.sha256',
            fingerprint: true
        )
    }
}


stage('Deploy Backend') {
    steps {
        withCredentials([
            sshUserPrivateKey(
                credentialsId: 'chatapp-backend-deploy',
                keyFileVariable: 'SSH_KEY',
                usernameVariable: 'SSH_USER'
            )
        ]) {
            sh '''
                set -eu

                BACKEND="10.20.2.4"
                STAGING="/opt/chatapp-staging"
                ARTIFACT="$WORKSPACE/$ARTIFACT_NAME"
                CHECKSUM="$ARTIFACT.sha256"
                DEPLOY_DIR="$WORKSPACE/artifact-deploy"

                test -s "$ARTIFACT"
                test -s "$CHECKSUM"

                echo "Verifying artifact checksum..."
                cd "$WORKSPACE"
                sha256sum -c "$ARTIFACT_NAME.sha256"

                echo "Extracting deployment artifact..."
                rm -rf "$DEPLOY_DIR"
                mkdir -p "$DEPLOY_DIR"

                tar -xzf "$ARTIFACT" -C "$DEPLOY_DIR"

                test -s "$DEPLOY_DIR/ChatApp.Api.dll"

                echo "Uploading packaged application..."
                scp -r \
                    -i "$SSH_KEY" \
                    -o IdentitiesOnly=yes \
                    -o BatchMode=yes \
                    -o StrictHostKeyChecking=yes \
                    "$DEPLOY_DIR/." \
                    "$SSH_USER@$BACKEND:$STAGING/"

                echo "Starting backend deployment..."
                ssh \
                    -i "$SSH_KEY" \
                    -o IdentitiesOnly=yes \
                    -o BatchMode=yes \
                    -o StrictHostKeyChecking=yes \
                    "$SSH_USER@$BACKEND" \
                    'sudo -n /usr/local/sbin/deploy-chatapp-backend'

                echo "Deployment script completed."
            '''
        }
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
